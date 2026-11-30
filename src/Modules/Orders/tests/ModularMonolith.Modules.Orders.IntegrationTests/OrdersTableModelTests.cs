using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using ModularMonolith.Modules.Orders.Infrastructure;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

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

        foreach (var name in new[] { nameof(Aggregate.Status), nameof(Aggregate.FollowUpPending) })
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

    [Test]
    public async Task Reference_has_a_unique_index()
    {
        var entity = FindOrder();

        var index = entity.GetIndexes()
            .SingleOrDefault(candidate => candidate.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(Aggregate.Reference)]));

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
            .FindEntityType(typeof(Aggregate))!;
    }
}
