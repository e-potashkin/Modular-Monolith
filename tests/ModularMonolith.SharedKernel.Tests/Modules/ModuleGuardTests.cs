using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Api.Hosting;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.SharedKernel.Tests.Modules;

/// <summary>AC-10: a host that finds no module refuses to serve, but the migration pass is exempt.</summary>
public sealed class ModuleGuardTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder().Build();

    [Test]
    public async Task With_no_module_registered_the_guard_throws_and_names_what_was_searched()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();

        var exception = await Assert.That(() => ModuleRegistry.EnsureAnyModuleRegistered(provider))
            .Throws<InvalidOperationException>();

        await Assert.That(exception!.Message).Contains("*.Modules.*");
        await Assert.That(exception!.Message).Contains("found");
    }

    [Test]
    public async Task With_a_module_registered_the_guard_does_not_throw()
    {
        var services = new ServiceCollection();
        services.AddModules(Configuration, typeof(OrdersFixtureModule).Assembly);
        using var provider = services.BuildServiceProvider();

        await Assert.That(() => ModuleRegistry.EnsureAnyModuleRegistered(provider)).ThrowsNothing();
    }

    [Test]
    [Arguments("migrate")]
    [Arguments("MIGRATE")]
    [Arguments("--urls", "migrate")]
    public async Task The_migration_pass_is_recognised_from_the_arguments(params string[] args)
    {
        await Assert.That(MigrationStartMode.IsRequested(args)).IsTrue();
    }

    [Test]
    [Arguments]
    [Arguments("--urls", "http://localhost:5000")]
    public async Task Serving_is_not_a_migration_pass(params string[] args)
    {
        await Assert.That(MigrationStartMode.IsRequested(args)).IsFalse();
    }
}
