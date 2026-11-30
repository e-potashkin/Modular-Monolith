using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// T13, AC-01: the round-trip budget spec §6 sets for an order command, made measurable. The
/// budget is two — the check-before-execute read and the write — and this suite fails the build
/// on a third, which is the whole point of building the counter rather than publishing a figure.
///
/// §6 names the aspect "round trips" and describes its measurement as "statements"; sad.md §11
/// settles it on round trips, and the batched insert is why the two differ once the lines live in
/// a table of their own.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class PlaceOrderRoundTripTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    /// <summary>
    /// A first placement: one read for the reference, one write for the order and its lines.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_first_placement_makes_two_round_trips(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var counter = new RoundTripCounter();
        await using var harness = PlaceOrderHarness.Create(Counting(counter));

        counter.Reset();
        var result = await harness.PlaceAsync("CALLER-REF-TRIPS-0001", TransitionTestKit.SeedLines, cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(counter.RoundTrips).IsEqualTo(2);
    }

    /// <summary>
    /// The same placement with ten lines instead of two. Counting statements would grow with the
    /// data; counting round trips does not, because the insert is one batched command.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_placement_with_more_lines_still_makes_two_round_trips(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var counter = new RoundTripCounter();
        await using var harness = PlaceOrderHarness.Create(Counting(counter));
        var lines = Enumerable.Range(1, 10)
            .Select(index => new OrderLine(Guid.CreateVersion7(), index))
            .ToArray();

        counter.Reset();
        var result = await harness.PlaceAsync("CALLER-REF-TRIPS-0002", lines, cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(counter.RoundTrips).IsEqualTo(2);
    }

    /// <summary>
    /// A retry that finds the order on its read needs no write, so it costs one round trip — the
    /// cheap half of the budget, not a second spend of it.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_matching_retry_makes_one_round_trip(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        const string reference = "CALLER-REF-TRIPS-0003";
        var counter = new RoundTripCounter();
        await using var harness = PlaceOrderHarness.Create(Counting(counter));

        var first = await harness.PlaceAsync(reference, TransitionTestKit.SeedLines, cancellationToken);

        counter.Reset();
        var retry = await harness.PlaceAsync(reference, TransitionTestKit.SeedLines, cancellationToken);

        await Assert.That(retry.IsError).IsFalse();
        await Assert.That(retry.Value).IsEqualTo(first.Value);
        await Assert.That(counter.RoundTrips).IsEqualTo(1);
    }

    /// <summary>
    /// A retry of a placement whose follow-up never completed re-runs that follow-up, and that
    /// costs more than the budget. It is outside the budget rather than over it: spec §6 excludes
    /// the work a handler does after the commit, and this retry exists only to redo exactly that.
    /// The figure is pinned so the cost is visible and a change to it is deliberate.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_retry_that_owes_follow_up_work_is_measured_outside_the_budget(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        const string reference = "CALLER-REF-TRIPS-0004";
        var counter = new RoundTripCounter();
        await using var harness = PlaceOrderHarness.Create(Counting(counter));

        harness.Probe.Failing = true;
        var first = await harness.PlaceAsync(reference, TransitionTestKit.SeedLines, cancellationToken);
        await Assert.That(first.IsError).IsTrue();

        harness.Probe.Failing = false;
        counter.Reset();
        var retry = await harness.PlaceAsync(reference, TransitionTestKit.SeedLines, cancellationToken);

        await Assert.That(retry.IsError).IsFalse();

        // Three: the read that finds the order by its reference, the tracked re-read that is the
        // only way back into the dispatcher, and the write that clears the mark once the handler
        // has succeeded. The re-raise itself issues no command — raising an event dirties no
        // column — so the two extra trips are the post-commit follow-up being redone, which §6
        // puts outside the budget.
        await Assert.That(counter.RoundTrips).IsEqualTo(3);
    }

    /// <summary>
    /// Puts the counter on the module's own context and on nothing else, through the seam EF
    /// Core offers for exactly this: a further options configuration, applied after the module's.
    /// Nothing in production changes to take the measurement.
    /// </summary>
    /// <param name="counter">The counter to register.</param>
    /// <returns>The registration to hand to the harness.</returns>
    private static Action<IServiceCollection> Counting(RoundTripCounter counter) =>
        services => services.AddSingleton<IDbContextOptionsConfiguration<OrdersDbContext>>(
            new CountingOptions(counter));

    private sealed class CountingOptions(RoundTripCounter counter)
        : IDbContextOptionsConfiguration<OrdersDbContext>
    {
        public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder optionsBuilder)
        {
            ArgumentNullException.ThrowIfNull(optionsBuilder);
            optionsBuilder.AddInterceptors(counter);
        }
    }
}
