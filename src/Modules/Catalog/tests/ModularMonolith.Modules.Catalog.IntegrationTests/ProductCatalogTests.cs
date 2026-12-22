using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Catalog.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Catalog.IntegrationTests;

/// <summary>AC-08: the service contract another module asks, resolved the way that module resolves it.</summary>
[NotInParallel(nameof(CatalogDatabase))]
public sealed class ProductCatalogTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await CatalogDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task Each_requested_product_gets_its_own_verdict_in_the_order_asked(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var active = ProductFixtures.Active(price: 19.99m);
        var discontinued = ProductFixtures.Discontinued();
        var unknown = Guid.CreateVersion7();
        await ProductFixtures.StoreAsync(cancellationToken, active, discontinued, ProductFixtures.Active("Not asked about"));

        var (verdicts, _) = await AskAsync([unknown, discontinued.Id, active.Id], cancellationToken);

        await Assert.That(verdicts.SequenceEqual<ProductVerdict>(
        [
            new ProductVerdict.NotHeld(unknown),
            new ProductVerdict.Discontinued(discontinued.Id),
            new ProductVerdict.CanBeOrdered(active.Id, 19.99m),
        ])).IsTrue();
    }

    [Test]
    public async Task A_hundred_products_cost_one_round_trip(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var products = ProductFixtures.Many(100);
        await ProductFixtures.StoreAsync(cancellationToken, products);

        var (verdicts, roundTrips) = await AskAsync([.. products.Select(product => product.Id)], cancellationToken);

        await Assert.That(verdicts.OfType<ProductVerdict.CanBeOrdered>().Count()).IsEqualTo(100);
        await Assert.That(roundTrips).IsEqualTo(1);
    }

    [Test]
    public async Task Asking_about_no_product_answers_nothing(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();

        var (verdicts, _) = await AskAsync([], cancellationToken);

        await Assert.That(verdicts).IsEmpty();
    }

    private static async Task<(IReadOnlyList<ProductVerdict> Verdicts, int RoundTrips)> AskAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        var counter = new RoundTripCounter();
        await using var host = await CatalogHttpHost.StartAsync(services =>
            services.AddSingleton<IDbContextOptionsConfiguration<CatalogDbContext>>(new CountingOptions(counter)));
        await using var scope = host.Services.CreateAsyncScope();

        var verdicts = await scope.ServiceProvider.GetRequiredService<IProductCatalog>()
            .GetVerdictsAsync(productIds, cancellationToken);

        return (verdicts, counter.RoundTrips);
    }
}
