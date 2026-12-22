using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.Events;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.TestUtilities;
using static ModularMonolith.Modules.Orders.IntegrationTests.TransitionTestKit;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// Confirming and cancelling through the real pipeline, dispatcher and PostgreSQL. Every
/// assertion on the order reads it back through a context of its own.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class ConfirmCancelOrderTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task Confirming_a_placed_order_records_it_as_confirmed_and_reports_success(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);

        var result = await SendAsync(harness, confirm: true, id, cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(await StoredStatusAsync(id, cancellationToken)).IsEqualTo(OrderStatus.Confirmed);
    }

    [Test]
    public async Task Cancelling_a_placed_order_records_it_as_cancelled_and_reports_success(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);

        var result = await SendAsync(harness, confirm: false, id, cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(await StoredStatusAsync(id, cancellationToken)).IsEqualTo(OrderStatus.Cancelled);
    }

    [Test]
    [Arguments(OrderStatus.Confirmed, true)]
    [Arguments(OrderStatus.Confirmed, false)]
    [Arguments(OrderStatus.Cancelled, true)]
    [Arguments(OrderStatus.Cancelled, false)]
    public async Task A_refused_transition_returns_the_catalog_error_and_leaves_the_order_unmoved(
        OrderStatus from,
        bool confirm,
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var id = await SeedAsync(from, cancellationToken);

        var result = await SendAsync(harness, confirm, id, cancellationToken);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError).IsEqualTo(OrderErrors.StateTransitionNotAllowed);
        await Assert.That(await StoredStatusAsync(id, cancellationToken)).IsEqualTo(from);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task An_unknown_identifier_returns_not_found_and_writes_nothing(bool confirm, CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();

        var result = await SendAsync(harness, confirm, Guid.CreateVersion7(), cancellationToken);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError).IsEqualTo(OrderErrors.OrderNotFound);
        await Assert.That((await PlaceOrderHarness.StoredAsync(cancellationToken)).Count).IsEqualTo(0);
    }

    /// <summary>Spec §6: at most two round trips, one read and one write.</summary>
    /// <param name="confirm">Confirm when true, cancel when false.</param>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_move_reads_once_and_writes_once(bool confirm, CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var counter = new RoundTripCounter();
        await using var harness = PlaceOrderHarness.Create(CountingOptions<OrdersDbContext>.Register(counter));
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);

        await SendAsync(harness, confirm, id, cancellationToken);

        await Assert.That(counter.RoundTrips).IsEqualTo(2);
    }

    /// <summary>
    /// AC-16: a handler that fails after the commit fails the request. The move stays stored,
    /// because the commit happened before the handler ran, and the command handler holds no code
    /// for the case.
    /// </summary>
    /// <param name="confirm">Confirm when true, cancel when false — the rule is the same for both.</param>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_transition_whose_event_handler_fails_fails_the_request_and_leaves_the_move_stored(
        bool confirm,
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var probe = new TransitionProbe { Failing = true };
        await using var harness = PlaceOrderHarness.Create(WithTransitionHandler(probe));
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);

        await Assert.That(async () => await SendAsync(harness, confirm, id, cancellationToken))
            .Throws<DomainEventDispatchException>();

        await Assert.That(probe.Deliveries).IsEqualTo(1);
        await Assert.That(await StoredStatusAsync(id, cancellationToken))
            .IsEqualTo(confirm ? OrderStatus.Confirmed : OrderStatus.Cancelled);
    }

    /// <summary>
    /// The mirror of the test above: a handler that succeeds leaves the answer a success, so only a
    /// failure flips it.
    /// </summary>
    /// <param name="confirm">Confirm when true, cancel when false.</param>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_transition_whose_event_handler_succeeds_reports_success(
        bool confirm,
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var probe = new TransitionProbe { Failing = false };
        await using var harness = PlaceOrderHarness.Create(WithTransitionHandler(probe));
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);

        var result = await SendAsync(harness, confirm, id, cancellationToken);

        await Assert.That(probe.Deliveries).IsEqualTo(1);
        await Assert.That(result.IsError).IsFalse();
        await Assert.That(await StoredStatusAsync(id, cancellationToken))
            .IsEqualTo(confirm ? OrderStatus.Confirmed : OrderStatus.Cancelled);
    }
}
