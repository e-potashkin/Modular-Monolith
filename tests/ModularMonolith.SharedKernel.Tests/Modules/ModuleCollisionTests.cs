using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.SharedKernel.Tests.Modules;

/// <summary>
/// A module owns its schema (AGENTS.md rule 1). Two modules claiming one name — or two names
/// differing only in capitalisation, which share a schema because the schema is the name
/// lower-cased — must be refused rather than both registered.
/// </summary>
public sealed class ModuleCollisionTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder().Build();

    [Test]
    public async Task Two_modules_claiming_one_name_are_refused_and_both_are_named()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => ModuleRegistry.EnsureNoCollisions([new FirstOrders(), new SecondOrders()]));

        await Assert.That(exception!.Message).Contains(nameof(FirstOrders));
        await Assert.That(exception!.Message).Contains(nameof(SecondOrders));
        await Assert.That(exception!.Message).Contains("Orders");
    }

    [Test]
    public async Task Two_modules_whose_names_differ_only_in_capitalisation_are_refused()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => ModuleRegistry.EnsureNoCollisions([new FirstOrders(), new ShoutingOrders()]));

        await Assert.That(exception!.Message).Contains(nameof(FirstOrders));
        await Assert.That(exception!.Message).Contains(nameof(ShoutingOrders));

        // Each module's own spelling, so the author can search for the one that is wrong.
        await Assert.That(exception!.Message).Contains("'ORDERS'");
    }

    [Test]
    public async Task Distinct_modules_are_accepted()
    {
        IModule[] modules = [new FirstOrders(), new Billing()];

        ModuleRegistry.EnsureNoCollisions(modules);

        await Assert.That(modules.Select(module => module.Schema)).IsEquivalentTo(["orders", "billing"]);
    }

    [Test]
    public async Task The_fixture_assembly_registers_without_a_collision()
    {
        var services = new ServiceCollection();
        services.AddModules(Configuration, typeof(OrdersFixtureModule).Assembly);

        await Assert.That(services.BuildServiceProvider().GetServices<IModule>()).IsNotEmpty();
    }

    [Test]
    public async Task An_assembly_whose_types_cannot_be_read_is_named_in_the_failure()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => ModuleRegistry.ExportedTypes(
                typeof(IModule).Assembly,
                _ => throw new TypeLoadException("a transitive dependency is missing")));

        await Assert.That(exception!.Message).Contains("ModularMonolith.SharedKernel.Api");
    }

    [Module("Orders")]
    private sealed class FirstOrders : ModuleBase;

    [Module("Orders")]
    private sealed class SecondOrders : ModuleBase;

    [Module("ORDERS")]
    private sealed class ShoutingOrders : ModuleBase;

    [Module("Billing")]
    private sealed class Billing : ModuleBase;
}
