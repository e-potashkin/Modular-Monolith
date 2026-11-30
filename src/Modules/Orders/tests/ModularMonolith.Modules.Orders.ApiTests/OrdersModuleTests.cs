using ModularMonolith.Modules.Orders.Api;
using ModularMonolith.Modules.Orders.Api.Controllers.V1;
using ModularMonolith.Modules.Orders.Infrastructure;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.Modules.Orders.ApiTests;

/// <summary>
/// What the module declares to the host. The schema is written out rather than recomputed from the
/// name: a test that repeats the implementation cannot catch the implementation changing.
/// </summary>
public sealed class OrdersModuleTests
{
    [Test]
    public async Task The_module_declares_its_name()
    {
        await Assert.That(new OrdersModule().Name).IsEqualTo("Orders");
    }

    [Test]
    public async Task The_module_owns_the_schema_its_context_maps_into()
    {
        var module = new OrdersModule();

        await Assert.That(module.Schema).IsEqualTo("orders");
        await Assert.That(module.Schema).IsEqualTo(OrdersDbContext.SchemaName);
    }

    [Test]
    public async Task The_modules_controllers_reach_the_pipeline_from_its_own_assembly()
    {
        var module = new OrdersModule();

        await Assert.That(module.PresentationAssembly).IsEqualTo(typeof(OrdersController).Assembly);
    }

    [Test]
    public async Task The_module_takes_the_shared_migration_order()
    {
        await Assert.That(new OrdersModule().MigrationOrder).IsEqualTo(ModuleBase.DefaultMigrationOrder);
    }
}
