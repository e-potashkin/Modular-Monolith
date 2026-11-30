using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using static ModularMonolith.Modules.Orders.IntegrationTests.TransitionTestKit;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// T9, AC-06b: the loser of a race is told to read again and is not retried (ADR-0003). The race
/// is made deterministic: a decorated unit of work commits a rival's change on a second connection
/// after the handler has read the order and before its save reaches the database, so the handler's
/// update meets a real xmin mismatch on real PostgreSQL. T12 owns the genuinely concurrent runs.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class ConfirmCancelOrderConcurrencyTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    [Test]
    [Arguments(true, false, OrderStatus.Cancelled)]
    [Arguments(false, true, OrderStatus.Confirmed)]
    [Arguments(true, true, OrderStatus.Confirmed)]
    [Arguments(false, false, OrderStatus.Cancelled)]
    public async Task The_loser_is_told_the_order_changed_and_the_order_shows_only_the_winners_change(
        bool handlerConfirms,
        bool rivalConfirms,
        OrderStatus expected,
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);
        var rival = new RivalCommit(id, rivalConfirms);
        await using var harness = PlaceOrderHarness.Create(WithRival(rival));

        var result = await SendAsync(harness, handlerConfirms, id, cancellationToken);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError).IsEqualTo(OrderErrors.OrderChangedConcurrently);
        await Assert.That(await StoredStatusAsync(id, cancellationToken)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task The_loser_is_not_retried(bool handlerConfirms, CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);
        var rival = new RivalCommit(id, rivalConfirms: !handlerConfirms);
        await using var harness = PlaceOrderHarness.Create(WithRival(rival));

        var result = await SendAsync(harness, handlerConfirms, id, cancellationToken);

        // A retry would reload, find the winner's status and answer with a lifecycle error, and
        // would save a second time. Exactly one save, and the conflict itself, proves neither happened.
        await Assert.That(rival.SaveAttempts).IsEqualTo(1);
        await Assert.That(result.FirstError.Code).IsEqualTo(OrderErrors.OrderChangedConcurrently.Code);
    }
}
