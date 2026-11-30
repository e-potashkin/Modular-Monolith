using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.ModuleName.Infrastructure;
using ModularMonolith.Modules.ModuleName.Infrastructure.Persistence;
using Aggregate = global::ModularMonolith.Modules.ModuleName.Domain.Entities.EntityName;

namespace ModularMonolith.Modules.ModuleName.IntegrationTests;

public sealed class EntityNameMappingTests
{
    [Test]
    public async Task Aggregate_maps_into_the_module_schema_with_a_bounded_required_reference()
    {
        using var context = new ModuleNameDbContextFactory().CreateDbContext([]);

        var entity = context.Model.FindEntityType(typeof(Aggregate));

        await Assert.That(entity).IsNotNull();
        await Assert.That(entity!.GetSchema() ?? context.Model.GetDefaultSchema())
            .IsEqualTo(ModuleNameDbContext.SchemaName);

        var reference = entity.FindProperty(nameof(Aggregate.Reference))!;
        await Assert.That(reference.GetMaxLength()).IsEqualTo(64);
        await Assert.That(reference.IsNullable).IsFalse();
        await Assert.That(entity.FindProperty(nameof(Aggregate.PlacedOn))!.IsNullable).IsFalse();
        await Assert.That(entity.FindPrimaryKey()!.Properties.Single().Name).IsEqualTo(nameof(Aggregate.Id));
    }
}
