using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.SharedKernel.Tests.Modules;

/// <summary>A test-local module: only the name is declared, everything else is a base-class default.</summary>
[Module("Orders", Description = "A fixture module")]
public sealed class OrdersFixtureModule : ModuleBase
{
    public override void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddSingleton<OrdersMarker>();
}

/// <summary>A second fixture, to compare defaults between modules.</summary>
[Module("Billing")]
public sealed class BillingFixtureModule : ModuleBase
{
    public override void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
    }
}

/// <summary>Marks that the fixture module's services were registered.</summary>
public sealed class OrdersMarker;

/// <summary>The defaults <see cref="ModuleBase"/> supplies, so a module declares only what differs.</summary>
public sealed class ModuleBaseTests
{
    [Test]
    public async Task Schema_is_the_module_name_lower_cased()
    {
        IModule module = new OrdersFixtureModule();

        await Assert.That(module.Schema).IsEqualTo("orders");
    }

    [Test]
    public async Task Name_comes_from_the_Module_attribute()
    {
        IModule module = new OrdersFixtureModule();

        await Assert.That(module.Name).IsEqualTo("Orders");
    }

    [Test]
    public async Task Presentation_assembly_is_the_module_types_own_assembly()
    {
        IModule module = new OrdersFixtureModule();

        await Assert.That(module.PresentationAssembly).IsEqualTo(typeof(OrdersFixtureModule).Assembly);
    }

    [Test]
    public async Task Migration_order_is_one_shared_default_after_the_platform_tables()
    {
        IModule orders = new OrdersFixtureModule();
        IModule billing = new BillingFixtureModule();

        // The core schema is applied at 0; every module shares one default after it.
        await Assert.That(orders.MigrationOrder).IsGreaterThan(0);
        await Assert.That(billing.MigrationOrder).IsEqualTo(orders.MigrationOrder);
    }
}
