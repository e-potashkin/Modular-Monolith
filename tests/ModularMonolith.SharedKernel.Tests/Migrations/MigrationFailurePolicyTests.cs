using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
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
    public async Task First_target_failing_stops_the_pass_as_systemic()
    {
        var attempted = new List<string>();
        var runner = RunnerWith(FailsFor("a", 0, attempted), Succeeds("b", 1, attempted), Succeeds("c", 2, attempted));

        await Assert.That(async () => await runner.RunAsync())
            .Throws<SystemicMigrationFailureException>();

        // Only the first target was attempted; nothing was applied after it.
        await Assert.That(attempted).IsEquivalentTo(new[] { "a" });
    }

    [Test]
    public async Task Later_target_failing_is_recorded_and_the_pass_continues()
    {
        var attempted = new List<string>();
        var runner = RunnerWith(Succeeds("a", 0, attempted), FailsFor("b", 1, attempted), Succeeds("c", 2, attempted));

        var result = await runner.RunAsync();

        await Assert.That(attempted).IsEquivalentTo(new[] { "a", "b", "c" });
        await Assert.That(result.Succeeded).IsEquivalentTo(new[] { "a", "c" });
        await Assert.That(result.Failed.Select(failure => failure.Target)).IsEquivalentTo(new[] { "b" });
        await Assert.That(result.IsComplete).IsFalse();
    }

    [Test]
    public async Task A_pass_with_no_failures_is_complete()
    {
        var attempted = new List<string>();
        var runner = RunnerWith(Succeeds("a", 0, attempted), Succeeds("b", 1, attempted));

        var result = await runner.RunAsync();

        await Assert.That(result.IsComplete).IsTrue();
        await Assert.That(result.Succeeded).IsEquivalentTo(new[] { "a", "b" });
        await Assert.That(result.Failed).IsEmpty();
    }

    [Test]
    public async Task Targets_are_applied_in_declared_order_with_core_first()
    {
        var applied = new List<string>();
        var runner = RunnerWith(
            Succeeds("orders", 2, applied),
            Succeeds("core", 0, applied),
            Succeeds("catalog", 1, applied));

        await runner.RunAsync();

        await Assert.That(applied).IsEquivalentTo(new[] { "core", "catalog", "orders" });
    }

    private static MigrationRunner RunnerWith(params MigrationTarget[] targets) =>
        new(EmptyProvider, targets, NullLogger<MigrationRunner>.Instance);

    private static MigrationTarget FailsFor(string name, int order, List<string> attempted) =>
        new(name, order, (_, _) =>
        {
            attempted.Add(name);
            throw new InvalidOperationException($"{name} could not be applied");
        });

    private static MigrationTarget Succeeds(string name, int order, List<string> applied) =>
        new(name, order, (_, _) =>
        {
            applied.Add(name);
            return Task.CompletedTask;
        });
}
