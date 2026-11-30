using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Infrastructure;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// The shape of the order_lines table as the EF model declares it, read from model metadata with
/// no database (ADR-0004: the lines are an owned collection of the order).
/// </summary>
public sealed class OrderLinesTableModelTests
{
    [Test]
    public async Task Lines_are_owned_by_the_order_with_no_dbset_of_their_own()
    {
        var entity = FindLine();

        await Assert.That(entity).IsNotNull();
        await Assert.That(entity!.IsOwned()).IsTrue();
        await Assert.That(entity.FindOwnership()!.PrincipalEntityType.ClrType).IsEqualTo(typeof(Aggregate));

        var dbSets = typeof(OrdersDbContext).GetProperties()
            .Where(property => property.PropertyType.IsGenericType
                && property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>))
            .Select(property => property.PropertyType.GetGenericArguments()[0]);

        await Assert.That(dbSets).DoesNotContain(typeof(OrderLine));
    }

    [Test]
    public async Task Table_is_named_order_lines_in_the_modules_schema()
    {
        var entity = FindLine();

        await Assert.That(entity).IsNotNull();
        await Assert.That(entity!.GetTableName()).IsEqualTo("order_lines");
        await Assert.That(entity.GetSchema() ?? entity.Model.GetDefaultSchema()).IsEqualTo(OrdersDbContext.SchemaName);
    }

    [Test]
    public async Task Key_is_the_composite_of_order_id_then_product_id()
    {
        var entity = FindLine();

        await Assert.That(entity).IsNotNull();

        var key = entity!.FindPrimaryKey();

        await Assert.That(key).IsNotNull();

        // Order matters: leading with OrderId lets the key also serve the foreign key.
        await Assert.That(key!.Properties.Select(property => property.GetColumnName()))
            .IsEquivalentTo(["OrderId", "ProductId"]);
        await Assert.That(key.Properties[0].GetColumnName()).IsEqualTo("OrderId");
        await Assert.That(key.Properties[1].GetColumnName()).IsEqualTo("ProductId");
    }

    [Test]
    public async Task Columns_are_required_and_pascal_cased()
    {
        var entity = FindLine();

        await Assert.That(entity).IsNotNull();

        foreach (var name in new[] { "OrderId", nameof(OrderLine.ProductId), nameof(OrderLine.Quantity) })
        {
            var property = entity!.FindProperty(name);

            await Assert.That(property).IsNotNull();
            await Assert.That(property!.IsNullable).IsFalse();
            await Assert.That(property.GetColumnName()).IsEqualTo(name);
        }
    }

    [Test]
    public async Task Foreign_key_to_the_order_cascades_and_needs_no_second_index()
    {
        var entity = FindLine();

        await Assert.That(entity).IsNotNull();

        var foreignKey = entity!.FindOwnership();

        await Assert.That(foreignKey).IsNotNull();
        await Assert.That(foreignKey!.DeleteBehavior).IsEqualTo(DeleteBehavior.Cascade);
        await Assert.That(foreignKey.Properties.Select(property => property.Name)).IsEquivalentTo(["OrderId"]);
        await Assert.That(entity.GetIndexes()).IsEmpty();
    }

    private static IEntityType? FindLine()
    {
        using var context = new OrdersDbContextFactory().CreateDbContext([]);

        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(OrderLine));
    }
}
