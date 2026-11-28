using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Api.Hosting;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Infrastructure.Migrations;

namespace ModularMonolith.Host.Tests;

/// <summary>
/// The second half of AC-10: a service whose dependencies contain no module refuses to serve, but
/// started to apply migrations it runs the pass normally — so a service with no module yet can
/// still migrate the platform's own tables.
/// </summary>
public sealed class MigrationStartModeTests
{
    [Test]
    [Arguments("migrate")]
    [Arguments("MIGRATE")]
    [Arguments("Migrate")]
    public async Task The_pass_is_requested_in_any_casing(string argument)
    {
        await Assert.That(MigrationStartMode.IsRequested([argument])).IsTrue();
    }

    [Test]
    public async Task Serving_is_the_default_when_the_argument_is_absent()
    {
        await Assert.That(MigrationStartMode.IsRequested([])).IsFalse();
        await Assert.That(MigrationStartMode.IsRequested(["serve"])).IsFalse();
    }

    [Test]
    public async Task The_pass_runs_with_no_module_registered_although_serving_would_refuse(
        CancellationToken cancellationToken)
    {
        using var host = HostWithNoModule();

        // The guard that protects serving refuses this very provider...
        await Assert.That(() => ModuleRegistry.EnsureAnyModuleRegistered(host.Services))
            .Throws<InvalidOperationException>();

        // ...and the migration pass still runs, because it is exempt. No module means no module
        // target, so the pass has nothing to apply and reports success.
        var exitCode = await MigrationStartMode.RunAsync(host, cancellationToken);

        await Assert.That(exitCode).IsEqualTo(0);
    }

    private static IHost HostWithNoModule()
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Services.AddLogging();
        builder.Services.AddSingleton<MigrationRunner>();

        return builder.Build();
    }
}
