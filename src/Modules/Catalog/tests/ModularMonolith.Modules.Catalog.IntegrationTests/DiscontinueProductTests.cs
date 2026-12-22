using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.Modules.Catalog.IntegrationTests;

/// <summary>Discontinuing a product over HTTP: the stored status, the published module event and a failing publisher.</summary>
[NotInParallel(nameof(CatalogDatabase))]
public sealed class DiscontinueProductTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await CatalogDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task An_active_product_is_stored_as_discontinued_and_published_once(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var product = ProductFixtures.Active();
        await ProductFixtures.StoreAsync(cancellationToken, product);
        var bus = new RecordingEventBus();
        var counter = new RoundTripCounter();
        await using var host = await StartAsync(bus, services =>
            services.AddSingleton<IDbContextOptionsConfiguration<CatalogDbContext>>(new CountingOptions(counter)));

        var response = await DiscontinueAsync(host, product.Id, cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await StoredStatusAsync(product.Id, cancellationToken)).IsEqualTo(ProductStatus.Discontinued);
        await Assert.That(bus.Published).IsEquivalentTo([(object)new ProductDiscontinuedModuleEvent(product.Id)]);

        // One read and one write: spec §6 allows two.
        await Assert.That(counter.RoundTrips).IsEqualTo(2);
    }

    [Test]
    public async Task A_discontinued_product_answers_409_and_publishes_nothing(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var product = ProductFixtures.Discontinued();
        await ProductFixtures.StoreAsync(cancellationToken, product);
        var bus = new RecordingEventBus();
        await using var host = await StartAsync(bus);
        var before = await CatalogDatabase.RowVersionsAsync(cancellationToken);

        var response = await DiscontinueAsync(host, product.Id, cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await CodeAsync(response, cancellationToken)).IsEqualTo("Catalog.ProductAlreadyDiscontinued");
        await Assert.That(await CatalogDatabase.RowVersionsAsync(cancellationToken)).IsEquivalentTo(before);
        await Assert.That(bus.Published).IsEmpty();
    }

    [Test]
    public async Task A_product_the_catalog_does_not_hold_answers_404_and_publishes_nothing(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var other = ProductFixtures.Active();
        await ProductFixtures.StoreAsync(cancellationToken, other);
        var bus = new RecordingEventBus();
        await using var host = await StartAsync(bus);

        var response = await DiscontinueAsync(host, Guid.CreateVersion7(), cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await CodeAsync(response, cancellationToken)).IsEqualTo("Catalog.ProductNotFound");
        await Assert.That(await StoredStatusAsync(other.Id, cancellationToken)).IsEqualTo(ProductStatus.Active);
        await Assert.That(bus.Published).IsEmpty();
    }

    /// <summary>
    /// AC-16: the publishing handler runs after the commit, so its failure fails the request and
    /// leaves the product discontinued. A repeat is refused, and nothing is ever published.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_failing_publisher_answers_500_with_the_product_stored_as_discontinued(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var product = ProductFixtures.Active();
        await ProductFixtures.StoreAsync(cancellationToken, product);
        var bus = new RecordingEventBus { Failing = true };
        using var logs = new LogCapture();
        await using var host = await StartAsync(bus, services => services.AddSingleton<ILoggerProvider>(logs));

        var response = await DiscontinueAsync(host, product.Id, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        bus.Failing = false;
        var repeat = await DiscontinueAsync(host, product.Id, cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        await Assert.That(body).Contains("Server.UnexpectedFailure");
        await Assert.That(body).DoesNotContain(RecordingEventBus.FailureMessage);
        await Assert.That(await StoredStatusAsync(product.Id, cancellationToken)).IsEqualTo(ProductStatus.Discontinued);
        await Assert.That(repeat.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(bus.Published).IsEmpty();
        await Assert.That(logs.Entries.Any(entry =>
            entry.Level == LogLevel.Error
            && entry.Category.EndsWith("DomainEventDispatchInterceptor", StringComparison.Ordinal)
            && entry.Everything.Contains("ProductDiscontinued", StringComparison.Ordinal))).IsTrue();
    }

    /// <summary>The Catalog does not know whether anyone listens: with the real bus and no handler it still answers.</summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task With_nobody_listening_the_request_still_succeeds(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var product = ProductFixtures.Active();
        await ProductFixtures.StoreAsync(cancellationToken, product);
        await using var host = await CatalogHttpHost.StartAsync();

        var response = await DiscontinueAsync(host, product.Id, cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    private static Task<CatalogHttpHost> StartAsync(IEventBus bus, Action<IServiceCollection>? configure = null) =>
        CatalogHttpHost.StartAsync(services =>
        {
            services.AddSingleton(bus);
            configure?.Invoke(services);
        });

    private static Task<HttpResponseMessage> DiscontinueAsync(CatalogHttpHost host, Guid id, CancellationToken cancellationToken) =>
        host.Client.PostAsync($"api/v1/products/{id}/discontinue", content: null, cancellationToken);

    private static async Task<string?> CodeAsync(HttpResponseMessage response, CancellationToken cancellationToken) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken)).GetProperty("code").GetString();

    private static async Task<ProductStatus> StoredStatusAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = CatalogDatabase.NewContext();
        return (await context.Set<Product>().AsNoTracking().SingleAsync(product => product.Id == id, cancellationToken)).Status;
    }

    /// <summary>Keeps what was published, and fails on demand.</summary>
    private sealed class RecordingEventBus : IEventBus
    {
        public const string FailureMessage = "The bus failed on purpose.";

        private readonly List<object> _published = [];

        public bool Failing { get; set; }

        public IReadOnlyList<object> Published => _published;

        public Task PublishAsync<T>(T moduleEvent, CancellationToken cancellationToken = default)
            where T : class
        {
            if (Failing)
            {
                throw new InvalidOperationException(FailureMessage);
            }

            _published.Add(moduleEvent);
            return Task.CompletedTask;
        }
    }
}
