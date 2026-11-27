using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ModularMonolith.SharedKernel.Application.Tenancy;
using ModularMonolith.SharedKernel.Infrastructure.Migrations;

namespace ModularMonolith.SharedKernel.Tests.Migrations;

/// <summary>
/// The migration failure policy: a failure with no prior success stops the pass as systemic; a
/// failure after at least one success is recorded and the pass continues.
/// </summary>
public sealed class MigrationFailurePolicyTests
{
    private static readonly IServiceProvider EmptyProvider = new ServiceCollection().BuildServiceProvider();

    [Test]
    public async Task First_tenant_failing_stops_the_pass_as_systemic()
    {
        var attempted = new List<string>();
        var runner = RunnerWith(AlwaysFails(attempted));

        await Assert.That(async () => await runner.RunForTenantsAsync(Tenants("a", "b", "c")))
            .Throws<SystemicMigrationFailureException>();

        // Only the first tenant was attempted; nothing was applied to the rest of the estate.
        await Assert.That(attempted).IsEquivalentTo(new[] { "a" });
    }

    [Test]
    public async Task Later_tenant_failing_is_recorded_and_the_pass_continues()
    {
        var attempted = new List<string>();
        var runner = RunnerWith(FailsFor("b", attempted));

        var result = await runner.RunForTenantsAsync(Tenants("a", "b", "c"));

        await Assert.That(attempted).IsEquivalentTo(new[] { "a", "b", "c" });
        await Assert.That(result.Succeeded).IsEquivalentTo(new[] { "a", "c" });
        await Assert.That(result.Failed.Select(failure => failure.TenantId)).IsEquivalentTo(new[] { "b" });
        await Assert.That(result.IsComplete).IsFalse();
    }

    [Test]
    public async Task A_pass_with_no_failures_is_complete()
    {
        var attempted = new List<string>();
        var runner = RunnerWith(FailsFor(null, attempted));

        var result = await runner.RunForTenantsAsync(Tenants("a", "b"));

        await Assert.That(result.IsComplete).IsTrue();
        await Assert.That(result.Succeeded).IsEquivalentTo(new[] { "a", "b" });
        await Assert.That(result.Failed).IsEmpty();
    }

    [Test]
    public async Task Targets_are_applied_in_declared_order_with_core_first()
    {
        var applied = new List<string>();
        var runner = new MigrationRunner(
            EmptyProvider,
            [
                Target("orders", 2, applied),
                Target("core", 0, applied),
                Target("catalog", 1, applied),
            ],
            NullLogger<MigrationRunner>.Instance);

        await runner.RunForTenantsAsync(Tenants("a"));

        await Assert.That(applied).IsEquivalentTo(new[] { "core", "catalog", "orders" });
    }

    private static MigrationRunner RunnerWith(MigrationTarget target) =>
        new(EmptyProvider, [target], NullLogger<MigrationRunner>.Instance);

    private static IReadOnlyList<Tenant> Tenants(params string[] ids) =>
        [.. ids.Select(id => new Tenant(id, id, $"connection-for-{id}"))];

    private static MigrationTarget AlwaysFails(List<string> attempted) =>
        new("core", 0, (_, connectionString, _) =>
        {
            attempted.Add(TenantOf(connectionString));
            throw new InvalidOperationException("relation already exists");
        });

    private static MigrationTarget FailsFor(string? failingTenant, List<string> attempted) =>
        new("core", 0, (_, connectionString, _) =>
        {
            var tenant = TenantOf(connectionString);
            attempted.Add(tenant);

            return tenant == failingTenant
                ? throw new InvalidOperationException($"tenant {tenant} is unreachable")
                : Task.CompletedTask;
        });

    private static MigrationTarget Target(string name, int order, List<string> applied) =>
        new(name, order, (_, _, _) =>
        {
            applied.Add(name);
            return Task.CompletedTask;
        });

    private static string TenantOf(string connectionString) =>
        connectionString.Replace("connection-for-", string.Empty, StringComparison.Ordinal);
}
