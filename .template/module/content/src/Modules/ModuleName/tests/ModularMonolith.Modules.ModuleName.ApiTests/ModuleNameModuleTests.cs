using ModularMonolith.Modules.ModuleName.Api;
using ModularMonolith.Modules.ModuleName.Api.Controllers.V1;
using ModularMonolith.Modules.ModuleName.Infrastructure;
using ModularMonolith.Modules.ModuleName.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.Modules.ModuleName.ApiTests;

/// <summary>
/// What the module declares to the host. The schema is written out rather than recomputed from the
/// name: a test that repeats the implementation cannot catch the implementation changing.
/// </summary>
public sealed class ModuleNameModuleTests
{
    [Test]
    public async Task The_module_declares_its_name()
    {
        await Assert.That(new ModuleNameModule().Name).IsEqualTo("ModuleName");
    }

    [Test]
    public async Task The_module_owns_the_schema_its_context_maps_into()
    {
        var module = new ModuleNameModule();

        await Assert.That(module.Schema).IsEqualTo("modulename");
        await Assert.That(module.Schema).IsEqualTo(ModuleNameDbContext.SchemaName);
    }

    [Test]
    public async Task The_modules_controllers_reach_the_pipeline_from_its_own_assembly()
    {
        var module = new ModuleNameModule();

        await Assert.That(module.PresentationAssembly).IsEqualTo(typeof(ModuleNameController).Assembly);
    }

    [Test]
    public async Task The_module_takes_the_shared_migration_order()
    {
        await Assert.That(new ModuleNameModule().MigrationOrder).IsEqualTo(ModuleBase.DefaultMigrationOrder);
    }
}
