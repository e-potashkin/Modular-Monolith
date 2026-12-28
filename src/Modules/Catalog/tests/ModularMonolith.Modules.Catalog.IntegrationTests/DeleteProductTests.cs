using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Contracts.Catalog.Requests;
using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.TestUtilities;

namespace ModularMonolith.Modules.Catalog.IntegrationTests;

/// <summary>Deleting a product over HTTP: the removed row and what other modules are told.</summary>
[NotInParallel(nameof(CatalogDatabase))]
public sealed class DeleteProductTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await CatalogDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task An_active_product_is_removed_and_published_as_discontinued(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var product = ProductFixtures.Active();
        await ProductFixtures.StoreAsync(cancellationToken, product);
        var bus = new RecordingEventBus();
        var counter = new RoundTripCounter();
        await using var host = await StartAsync(bus, CountingOptions<CatalogDbContext>.Register(counter));

        var response = await DeleteAsync(host, product.Id, cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await StoredIdsAsync(cancellationToken)).IsEmpty();
        await Assert.That(bus.Published).IsEquivalentTo([(object)new ProductDiscontinuedModuleEvent(product.Id)]);

        // One read and one write.
        await Assert.That(counter.RoundTrips).IsEqualTo(2);
    }

    [Test]
    public async Task A_discontinued_product_is_removed_and_nothing_is_published(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var product = ProductFixtures.Discontinued();
        await ProductFixtures.StoreAsync(cancellationToken, product);
        var bus = new RecordingEventBus();
        await using var host = await StartAsync(bus);

        var response = await DeleteAsync(host, product.Id, cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await StoredIdsAsync(cancellationToken)).IsEmpty();
        await Assert.That(bus.Published).IsEmpty();
    }

    [Test]
    public async Task A_product_the_catalog_does_not_hold_answers_404_and_removes_nothing(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var other = ProductFixtures.Active();
        await ProductFixtures.StoreAsync(cancellationToken, other);
        var bus = new RecordingEventBus();
        await using var host = await StartAsync(bus);

        var response = await DeleteAsync(host, Guid.CreateVersion7(), cancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(problem.GetProperty("code").GetString()).IsEqualTo("Catalog.ProductNotFound");
        await Assert.That(await StoredIdsAsync(cancellationToken)).IsEquivalentTo([other.Id]);
        await Assert.That(bus.Published).IsEmpty();
    }

    [Test]
    public async Task The_name_of_a_deleted_product_is_free_again(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var product = ProductFixtures.Active();
        await ProductFixtures.StoreAsync(cancellationToken, product);
        await using var host = await CatalogHttpHost.StartAsync();
        await DeleteAsync(host, product.Id, cancellationToken);

        var response = await host.Client.PostAsJsonAsync(
            "api/v1/products", new AddProductRequest(product.Name.Value, 1m), cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    private static Task<CatalogHttpHost> StartAsync(IEventBus bus, Action<IServiceCollection>? configure = null) =>
        CatalogHttpHost.StartAsync(services =>
        {
            services.AddSingleton(bus);
            configure?.Invoke(services);
        });

    private static Task<HttpResponseMessage> DeleteAsync(CatalogHttpHost host, Guid id, CancellationToken cancellationToken) =>
        host.Client.DeleteAsync(new Uri($"api/v1/products/{id}", UriKind.Relative), cancellationToken);

    private static async Task<List<Guid>> StoredIdsAsync(CancellationToken cancellationToken)
    {
        await using var context = CatalogDatabase.NewContext();
        return await context.Set<Product>().Select(product => product.Id).ToListAsync(cancellationToken);
    }

    /// <summary>Keeps what was published.</summary>
    private sealed class RecordingEventBus : IEventBus
    {
        private readonly List<object> _published = [];

        public IReadOnlyList<object> Published => _published;

        public Task PublishAsync<T>(T moduleEvent, CancellationToken cancellationToken = default)
            where T : class
        {
            _published.Add(moduleEvent);
            return Task.CompletedTask;
        }
    }
}
