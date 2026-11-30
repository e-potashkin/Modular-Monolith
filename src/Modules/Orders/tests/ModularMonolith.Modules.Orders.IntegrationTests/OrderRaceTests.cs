using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using static ModularMonolith.Modules.Orders.IntegrationTests.ConcurrencyRaceKit;
using static ModularMonolith.Modules.Orders.IntegrationTests.TransitionTestKit;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// T12, AC-04b and AC-06b: the two rules that only hold under load. Each runs several real
/// requests at once against the same real PostgreSQL row, held at their saves by
/// <see cref="SaveGate"/> so the overlap is guaranteed rather than hoped for.
///
/// <see cref="ConfirmCancelOrderConcurrencyTests"/> proves the same transition rule with a rival
/// committing at a chosen point; these prove it with the requests genuinely running together.
/// Both tests share this assembly's one container and one Respawn reset, which is what keeps the
/// module's suite inside its three-minute budget.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class OrderRaceTests
{
    private const int Attempts = 4;

    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    /// <summary>
    /// AC-04b. Every attempt carries one caller reference and all of them save together, so each
    /// has already found no order on its check-before-execute read. The unique index is what
    /// decides the race, and the losers recover through a fresh context — on a transaction
    /// PostgreSQL has aborted, nothing else can read.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Concurrent_identical_placements_leave_one_order_and_every_attempt_gets_its_identifier(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        const string reference = "CALLER-REF-RACE-000001";
        await using var harness = PlaceOrderHarness.Create(WithGate(new SaveGate(Attempts)));

        var results = await Task.WhenAll(Enumerable.Range(0, Attempts).Select(_ =>
            harness.PlaceAsync(reference, SeedLines, cancellationToken)));

        foreach (var result in results)
        {
            await Assert.That(result.IsError).IsFalse();
        }

        await Assert.That(results.Select(result => result.Value).Distinct().Count()).IsEqualTo(1);

        var stored = await PlaceOrderHarness.StoredAsync(cancellationToken);
        await Assert.That(stored.Count).IsEqualTo(1);
        await Assert.That(stored[0].Reference).IsEqualTo(reference);
        await Assert.That(stored[0].Id).IsEqualTo(results[0].Value);
    }

    /// <summary>
    /// AC-06b. Both requests read the placed order, so the aggregate's guard allows both moves;
    /// only the concurrency token can separate them. The loser is told to read again, and the
    /// order ends in the winner's state rather than in both.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_confirm_and_a_cancel_racing_on_one_order_leave_it_in_exactly_one_of_the_two_states(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);
        await using var harness = PlaceOrderHarness.Create(WithGate(new SaveGate(2)));

        var confirming = SendAsync(harness, confirm: true, id, cancellationToken);
        var cancelling = SendAsync(harness, confirm: false, id, cancellationToken);
        var results = await Task.WhenAll(confirming, cancelling);

        var winners = results.Count(result => !result.IsError);
        await Assert.That(winners).IsEqualTo(1);

        var loser = results.Single(result => result.IsError);
        await Assert.That(loser.FirstError).IsEqualTo(OrderErrors.OrderChangedConcurrently);

        // The winner's move is the one the row shows, and the row shows only one.
        var expected = results[0].IsError ? OrderStatus.Cancelled : OrderStatus.Confirmed;
        await Assert.That(await StoredStatusAsync(id, cancellationToken)).IsEqualTo(expected);
    }
}
