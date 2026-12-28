using ModularMonolith.Modules.Catalog.Domain.Entities;

namespace ModularMonolith.Modules.Catalog.IntegrationTests;

/// <summary>Products a test starts from, and the call that stores them.</summary>
internal static class ProductFixtures
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 15, 0, TimeSpan.Zero);

    /// <summary>An active product.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="price">Its price.</param>
    /// <returns>The product, with no event waiting.</returns>
    public static Product Active(string name = "Product 0001", decimal price = 19.99m)
    {
        var product = Product.Add(name, price, Now).Value;
        product.ClearDomainEvents();
        return product;
    }

    /// <summary>A discontinued product.</summary>
    /// <param name="name">Its name.</param>
    /// <returns>The product, with no event waiting.</returns>
    public static Product Discontinued(string name = "Product 0002")
    {
        var product = Active(name, 5m);
        product.Discontinue(Now);
        product.ClearDomainEvents();
        return product;
    }

    /// <summary>Active products named so that their order by name is their order here.</summary>
    /// <param name="count">How many.</param>
    /// <returns>The products.</returns>
    public static Product[] Many(int count) =>
        [.. Enumerable.Range(1, count).Select(index => Active($"Product {index:D4}"))];

    /// <summary>Stores the products through a context of its own.</summary>
    /// <param name="cancellationToken">Observed while the rows are written.</param>
    /// <param name="products">What to store.</param>
    /// <returns>The running write.</returns>
    public static async Task StoreAsync(CancellationToken cancellationToken, params Product[] products)
    {
        await using var context = CatalogDatabase.NewContext();
        context.AddRange(products);
        await context.SaveChangesAsync(cancellationToken);
    }
}
