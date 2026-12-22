using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.ModuleName.Domain.Entities;
using ModularMonolith.Modules.ModuleName.Infrastructure;
using ModularMonolith.Modules.ModuleName.Infrastructure.Persistence;

namespace ModularMonolith.Modules.ModuleName.IntegrationTests;

public sealed class EntityNameMappingTests
{
    [Test]
    public async Task Aggregate_maps_into_the_module_schema_with_a_bounded_required_name()
    {
        using var context = new ModuleNameDbContextFactory().CreateDbContext([]);

        var entity = context.Model.FindEntityType(typeof(EntityName));

        await Assert.That(entity).IsNotNull();
        await Assert.That(entity!.GetSchema() ?? context.Model.GetDefaultSchema())
            .IsEqualTo(ModuleNameDbContext.SchemaName);

        var name = entity.FindProperty(nameof(EntityName.Name))!;
        await Assert.That(name.GetMaxLength()).IsEqualTo(64);
        await Assert.That(name.IsNullable).IsFalse();
        await Assert.That(entity.FindProperty(nameof(EntityName.PlacedOn))!.IsNullable).IsFalse();
        await Assert.That(entity.FindPrimaryKey()!.Properties.Single().Name).IsEqualTo(nameof(EntityName.Id));
    }
}
