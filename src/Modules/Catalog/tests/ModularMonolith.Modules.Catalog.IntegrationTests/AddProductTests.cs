using System.Net;
using System.Net.Http.Json;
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
        await Assert.That(stored.Name).IsEqualTo("Product 0001");
        await Assert.That(stored.Price).IsEqualTo(19.99m);
        await Assert.That(stored.Status).IsEqualTo(ProductStatus.Active);
    }

    /// <summary>AC-01: the identifier is the product's identity, so a name may repeat.</summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_name_another_product_carries_is_accepted(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        await using var host = await CatalogHttpHost.StartAsync();
        var request = new AddProductRequest("Product 0001", 0m);

        await host.Client.PostAsJsonAsync("api/v1/products", request, cancellationToken);
        var second = await host.Client.PostAsJsonAsync("api/v1/products", request, cancellationToken);

        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That((await StoredAsync(cancellationToken)).Count).IsEqualTo(2);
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

    private static async Task<List<Product>> StoredAsync(CancellationToken cancellationToken)
    {
        await using var context = CatalogDatabase.NewContext();
        return await context.Set<Product>().AsNoTracking().ToListAsync(cancellationToken);
    }
}
