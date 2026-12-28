using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Infrastructure;
using ModularMonolith.Modules.Catalog.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Catalog.IntegrationTests;

[NotInParallel(nameof(CatalogDatabase))]
public sealed class ProductMappingTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await CatalogDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task The_product_maps_into_the_module_schema_as_designed()
    {
        using var context = new CatalogDbContextFactory().CreateDbContext([]);
        var entity = context.Model.FindEntityType(typeof(Product))!;

        await Assert.That(entity.GetTableName()).IsEqualTo("products");
        await Assert.That(entity.GetSchema() ?? context.Model.GetDefaultSchema()).IsEqualTo(CatalogDbContext.SchemaName);
        await Assert.That(entity.FindPrimaryKey()!.Properties.Single().Name).IsEqualTo(nameof(Product.Id));
        await Assert.That(entity.FindProperty(nameof(Product.Name))!.GetMaxLength()).IsEqualTo(200);
        await Assert.That(entity.FindProperty(nameof(Product.Price))!.GetColumnType()).IsEqualTo("numeric");
        await Assert.That(entity.GetProperties().Any(property => property.IsNullable)).IsFalse();

        var index = entity.GetIndexes().Single();
        await Assert.That(index.GetDatabaseName()).IsEqualTo("IX_products_Name_Id");
        await Assert.That(index.IsUnique).IsFalse();
    }

    [Test]
    public async Task A_product_reads_back_as_it_was_stored(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        var product = Product.Add("Product 0001", 19.990001m, DateTimeOffset.UtcNow).Value;
        product.Discontinue(DateTimeOffset.UtcNow);

        await using (var writing = CatalogDatabase.NewContext())
        {
            writing.Add(product);
            await writing.SaveChangesAsync(cancellationToken);
        }

        await using var reading = CatalogDatabase.NewContext();
        var stored = await reading.Set<Product>().SingleAsync(cancellationToken);

        await Assert.That(stored.Id).IsEqualTo(product.Id);
        await Assert.That(stored.Name.Value).IsEqualTo("Product 0001");
        await Assert.That(stored.Price.Value).IsEqualTo(19.990001m);
        await Assert.That(stored.Status).IsEqualTo(ProductStatus.Discontinued);
    }
}
