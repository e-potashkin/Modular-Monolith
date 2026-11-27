using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.SharedKernel.Tests.Modules;

/// <summary>Each host gets its own module registrations; nothing is held in static state.</summary>
public sealed class ModuleRegistryTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder().Build();

    [Test]
    public async Task Two_service_collections_in_one_process_each_see_only_their_own_modules()
    {
        var withModules = new ServiceCollection();
        withModules.AddModules(Configuration, typeof(OrdersFixtureModule).Assembly);

        // The Api assembly contains ModuleBase (abstract) but no concrete module.
        var withoutModules = new ServiceCollection();
        withoutModules.AddModules(Configuration, typeof(IModule).Assembly);

        var first = withModules.BuildServiceProvider().GetServices<IModule>().Select(m => m.Name).ToList();
        var second = withoutModules.BuildServiceProvider().GetServices<IModule>().Select(m => m.Name).ToList();

        await Assert.That(first).Contains("Orders");
        await Assert.That(second).IsEmpty();
    }

    [Test]
    public async Task A_later_registration_does_not_change_an_earlier_collections_modules()
    {
        var earlier = new ServiceCollection();
        earlier.AddModules(Configuration, typeof(OrdersFixtureModule).Assembly);
        var before = earlier.BuildServiceProvider().GetServices<IModule>().Count();

        new ServiceCollection().AddModules(Configuration, typeof(IModule).Assembly);

        var after = earlier.BuildServiceProvider().GetServices<IModule>().Count();
        await Assert.That(after).IsEqualTo(before);
    }

    [Test]
    public async Task Each_discovered_module_registers_its_own_services()
    {
        var services = new ServiceCollection();
        services.AddModules(Configuration, typeof(OrdersFixtureModule).Assembly);

        await Assert.That(services.BuildServiceProvider().GetService<OrdersMarker>()).IsNotNull();
    }
}
