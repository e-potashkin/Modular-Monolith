using ModularMonolith.Modules.Catalog.Api;
using ModularMonolith.Modules.Catalog.Infrastructure;
using ModularMonolith.Modules.Catalog.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.Modules.Catalog.ApiTests;

/// <summary>
/// What the module declares to the host. The schema is written out rather than recomputed from the
/// name: a test that repeats the implementation cannot catch the implementation changing.
/// </summary>
public sealed class CatalogModuleTests
{
    [Test]
    public async Task The_module_declares_its_name()
    {
        await Assert.That(new CatalogModule().Name).IsEqualTo("Catalog");
    }

    [Test]
    public async Task The_module_owns_the_schema_its_context_maps_into()
    {
        var module = new CatalogModule();

        await Assert.That(module.Schema).IsEqualTo("catalog");
        await Assert.That(module.Schema).IsEqualTo(CatalogDbContext.SchemaName);
    }

    [Test]
    public async Task The_modules_controllers_reach_the_pipeline_from_its_own_assembly()
    {
        var module = new CatalogModule();

        await Assert.That(module.PresentationAssembly).IsEqualTo(typeof(CatalogModule).Assembly);
    }

    [Test]
    public async Task The_module_takes_the_shared_migration_order()
    {
        await Assert.That(new CatalogModule().MigrationOrder).IsEqualTo(ModuleBase.DefaultMigrationOrder);
    }
}
