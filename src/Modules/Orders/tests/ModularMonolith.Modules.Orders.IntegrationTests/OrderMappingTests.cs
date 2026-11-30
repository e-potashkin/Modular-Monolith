using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Orders.Infrastructure;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

public sealed class OrderMappingTests
{
    [Test]
    public async Task Aggregate_maps_into_the_module_schema_with_a_bounded_required_reference()
    {
        using var context = new OrdersDbContextFactory().CreateDbContext([]);

        var entity = context.Model.FindEntityType(typeof(Aggregate));

        await Assert.That(entity).IsNotNull();
        await Assert.That(entity!.GetSchema() ?? context.Model.GetDefaultSchema())
            .IsEqualTo(OrdersDbContext.SchemaName);

        var reference = entity.FindProperty(nameof(Aggregate.Reference))!;
        await Assert.That(reference.GetMaxLength()).IsEqualTo(64);
        await Assert.That(reference.IsNullable).IsFalse();
        await Assert.That(entity.FindProperty(nameof(Aggregate.PlacedOn))!.IsNullable).IsFalse();
        await Assert.That(entity.FindPrimaryKey()!.Properties.Single().Name).IsEqualTo(nameof(Aggregate.Id));
    }
}
