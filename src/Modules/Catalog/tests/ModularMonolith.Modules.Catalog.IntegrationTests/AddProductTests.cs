using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ModularMonolith.Contracts.Catalog.Requests;
using ModularMonolith.Contracts.Catalog.Responses;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.TestUtilities;

namespace ModularMonolith.Modules.Catalog.IntegrationTests;

/// <summary>Adding a product over HTTP, down to the stored row.</summary>
[NotInParallel(nameof(CatalogDatabase))]
public sealed class AddProductTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await CatalogDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task An_added_product_is_stored_active(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        await using var host = await CatalogHttpHost.StartAsync();

        var response = await host.Client.PostAsJsonAsync(
            "api/v1/products", new AddProductRequest("Product 0001", 19.99m), cancellationToken);
        var body = await response.Content.ReadFromJsonAsync<AddProductResponse>(cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var stored = (await StoredAsync(cancellationToken)).Single();
        await Assert.That(stored.Id).IsEqualTo(body!.Id);
        await Assert.That(stored.Name.Value).IsEqualTo("Product 0001");
        await Assert.That(stored.Price.Value).IsEqualTo(19.99m);
        await Assert.That(stored.Status).IsEqualTo(ProductStatus.Active);
    }

    [Test]
    [Arguments("Product 0001")]
    [Arguments("PRODUCT 0001")]
    [Arguments("  Product 0001  ")]
    public async Task A_name_another_product_carries_answers_409_and_stores_nothing(
        string name,
        CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        await using var host = await CatalogHttpHost.StartAsync();
        await AddAsync(host, "Product 0001", cancellationToken);

        var response = await AddAsync(host, name, cancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(problem.GetProperty("code").GetString()).IsEqualTo("Catalog.ProductNameTaken");
        await Assert.That((await StoredAsync(cancellationToken)).Count).IsEqualTo(1);
    }

    /// <summary>The database holds the rule, so requests that race cannot both win.</summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Requests_that_race_for_one_name_store_one_product(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        await using var host = await CatalogHttpHost.StartAsync();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => AddAsync(host, "Product 0001", cancellationToken)));

        await Assert.That(responses.Count(response => response.StatusCode == HttpStatusCode.Created)).IsEqualTo(1);
        await Assert.That(responses.Count(response => response.StatusCode == HttpStatusCode.Conflict)).IsEqualTo(4);
        await Assert.That((await StoredAsync(cancellationToken)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task Adding_a_product_makes_one_round_trip(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var counter = new RoundTripCounter();
        await using var host = await CatalogHttpHost.StartAsync(CountingOptions<CatalogDbContext>.Register(counter));

        var response = await host.Client.PostAsJsonAsync(
            "api/v1/products", new AddProductRequest("Product 0001", 19.99m), cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(counter.RoundTrips).IsEqualTo(1);
    }

    [Test]
    public async Task A_refused_product_stores_nothing(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        await using var host = await CatalogHttpHost.StartAsync();

        var response = await host.Client.PostAsJsonAsync(
            "api/v1/products", new AddProductRequest(new string('x', 201), 1m), cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await StoredAsync(cancellationToken)).IsEmpty();
    }

    private static Task<HttpResponseMessage> AddAsync(
        CatalogHttpHost host,
        string name,
        CancellationToken cancellationToken) =>
        host.Client.PostAsJsonAsync("api/v1/products", new AddProductRequest(name, 1m), cancellationToken);

    private static async Task<List<Product>> StoredAsync(CancellationToken cancellationToken)
    {
        await using var context = CatalogDatabase.NewContext();
        return await context.Set<Product>().AsNoTracking().ToListAsync(cancellationToken);
    }
}
