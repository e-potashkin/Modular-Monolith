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

    [Test]
    public async Task The_migration_pass_runs_before_the_guard_that_refuses_to_serve(CancellationToken cancellationToken)
    {
        // The exemption is not a property of MigrationStartMode: it is the ORDER of two statements
        // in the composition root. The pass must return before the serving guard runs, or a host
        // with no module could never migrate — the half of AC-10 that lets a service migrate the
        // platform's own tables before it has a module. Swapping them passes every other test, so
        // the order is asserted here, on the file that holds it.
        var program = await File.ReadAllTextAsync(ProgramPath(), cancellationToken);

        var migrateBranch = program.IndexOf("MigrationStartMode.IsRequested(args)", StringComparison.Ordinal);
        var servingGuard = program.IndexOf("ModuleRegistry.EnsureAnyModuleRegistered", StringComparison.Ordinal);

        await Assert.That(migrateBranch).IsGreaterThanOrEqualTo(0).Because("the migrate branch was not found in Program.cs");
        await Assert.That(servingGuard).IsGreaterThanOrEqualTo(0).Because("the serving guard was not found in Program.cs");
        await Assert.That(migrateBranch).IsLessThan(servingGuard)
            .Because("the migration pass must return before the guard, or a host with no module cannot migrate");

        // And the branch must actually return, rather than falling through into the guard.
        var branch = program[migrateBranch..servingGuard];
        await Assert.That(branch).Contains("return;");
    }

    private static string ProgramPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ModularMonolith.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");

        return Path.Combine(root, "src", "Host", "ModularMonolith.Host", "Program.cs");
    }

    private static IHost HostWithNoModule()
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Services.AddLogging();
        builder.Services.AddSingleton<MigrationRunner>();

        return builder.Build();
    }
}
