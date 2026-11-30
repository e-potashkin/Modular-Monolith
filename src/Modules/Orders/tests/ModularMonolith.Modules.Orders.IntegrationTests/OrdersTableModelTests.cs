using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// The shape of the orders table as the EF model declares it, read from model metadata with no
/// database. These are the assertions the generated migration is reviewed against.
/// </summary>
public sealed class OrdersTableModelTests
{
    [Test]
    public async Task Table_is_named_orders_in_the_modules_schema()
    {
        var entity = FindOrder();

        await Assert.That(entity.GetTableName()).IsEqualTo("orders");
        await Assert.That(entity.GetSchema() ?? entity.Model.GetDefaultSchema()).IsEqualTo(OrdersDbContext.SchemaName);
    }

    [Test]
    public async Task Status_and_follow_up_flag_are_required_and_carry_no_database_default()
    {
        var entity = FindOrder();

        foreach (var name in new[] { nameof(Order.Status), nameof(Order.FollowUpPending) })
        {
            var property = entity.FindProperty(name);

            await Assert.That(property).IsNotNull();
            await Assert.That(property!.IsNullable).IsFalse();
            await Assert.That(property.GetDefaultValueSql()).IsNull();

            // Asserted as the absence of the annotation, not through GetDefaultValue(): for a
            // non-nullable value type that call answers with the CLR default — Placed, false —
            // whether or not a default was ever configured, so it can never be null here.
            await Assert.That(property.FindAnnotation(RelationalAnnotationNames.DefaultValue)).IsNull();
        }
    }

    /// <summary>
    /// The column keeps its limit although nothing can now reach it: <c>Order.Place</c> refuses
    /// an over-long reference before any SQL runs, so the database is the backstop rather than
    /// the first guard. Provoking it behaviourally would mean bypassing the aggregate, which
    /// would test the bypass; what is worth pinning is that the backstop is still declared.
    /// </summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Reference_is_capped_at_the_length_the_aggregate_enforces()
    {
        await using var context = OrdersDatabase.NewContext();

        var reference = context.Model.FindEntityType(typeof(Order))!.FindProperty(nameof(Order.Reference))!;

        await Assert.That(reference.GetMaxLength()).IsEqualTo(Order.ReferenceMaxLength);
        await Assert.That(reference.IsNullable).IsFalse();
    }

    [Test]
    public async Task Reference_has_a_unique_index()
    {
        var entity = FindOrder();

        var index = entity.GetIndexes()
            .SingleOrDefault(candidate => candidate.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(Order.Reference)]));

        await Assert.That(index).IsNotNull();
        await Assert.That(index!.IsUnique).IsTrue();
    }

    [Test]
    public async Task Row_version_is_the_xmin_system_column_used_as_the_concurrency_token()
    {
        var entity = FindOrder();

        var tokens = entity.GetProperties().Where(property => property.IsConcurrencyToken).ToList();

        await Assert.That(tokens).Count().IsEqualTo(1);
        await Assert.That(tokens[0].GetColumnName()).IsEqualTo("xmin");
        await Assert.That(tokens[0].GetColumnType()).IsEqualTo("xid");
    }

    private static IEntityType FindOrder()
    {
        using var context = new OrdersDbContextFactory().CreateDbContext([]);

        return context.GetService<IDesignTimeModel>().Model
            .FindEntityType(typeof(Order))!;
    }
}
