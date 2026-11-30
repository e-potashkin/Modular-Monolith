using ErrorOr;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.Events;
using ModularMonolith.SharedKernel.Application.Messaging;
using static ModularMonolith.Modules.Orders.IntegrationTests.TransitionTestKit;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// T9: confirming and cancelling through the real pipeline, dispatcher and PostgreSQL. Every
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

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_refusal_writes_one_warning_with_the_code_and_the_identifier_and_no_caller_input(
        bool confirm,
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var confirmed = await SeedAsync(OrderStatus.Confirmed, cancellationToken);
        var unknown = Guid.CreateVersion7();

        await SendAsync(harness, confirm, confirmed, cancellationToken);
        await SendAsync(harness, confirm, unknown, cancellationToken);

        var handlerName = confirm ? "ConfirmOrderCommandHandler" : "CancelOrderCommandHandler";
        var warnings = harness.Logs.Entries
            .Where(entry => entry.Level == LogLevel.Warning && entry.Category.Contains(handlerName, StringComparison.Ordinal))
            .ToList();

        // One per refusal: the refused transition, then the unknown identifier.
        await Assert.That(warnings.Count).IsEqualTo(2);
        await Assert.That(warnings[0].Everything).Contains("Orders.StateTransitionNotAllowed");
        await Assert.That(warnings[0].Everything).Contains(confirmed.ToString());
        await Assert.That(warnings[1].Everything).Contains("Orders.OrderNotFound");
        await Assert.That(warnings[1].Everything).Contains(unknown.ToString());

        foreach (var entry in harness.Logs.Entries)
        {
            await Assert.That(entry.Everything.Contains("CALLER-REF-SENSITIVE", StringComparison.OrdinalIgnoreCase)).IsFalse();
            foreach (var line in SeedLines)
            {
                await Assert.That(entry.Everything.Contains(line.ProductId.ToString(), StringComparison.OrdinalIgnoreCase)).IsFalse();
            }
        }
    }

    /// <summary>
    /// AC-13: a handler that fails after the commit makes the action the caller asked for report
    /// failure. The move itself stays stored, because the commit happened before the handler ran.
    /// The code is the transition path's own: unlike a placement, the caller cannot retry the move
    /// to re-run the work, because AC-06 refuses a repeated transition.
    /// </summary>
    /// <param name="confirm">Confirm when true, cancel when false — the rule is the same for both.</param>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_transition_whose_follow_up_fails_reports_failure_and_leaves_the_move_stored(
        bool confirm,
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var probe = new TransitionFollowUpProbe { Failing = true };
        await using var harness = PlaceOrderHarness.Create(WithTransitionFollowUp(probe));
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);

        var result = await SendAsync(harness, confirm, id, cancellationToken);

        await Assert.That(probe.Deliveries).IsEqualTo(1);
        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Code).IsEqualTo(OrderErrors.TransitionFollowUpIncomplete.Code);
        await Assert.That(result.FirstError.Type).IsEqualTo(ErrorType.Failure);
        await Assert.That(result.FirstError.Metadata!["orderId"]).IsEqualTo(id);
        await Assert.That(await StoredStatusAsync(id, cancellationToken))
            .IsEqualTo(confirm ? OrderStatus.Confirmed : OrderStatus.Cancelled);

        // The unfinished-follow-up mark belongs to the placement path alone — sad.md states it and
        // AC-13b is written for a placement. The transition reports its failed follow-up and marks
        // nothing, because the caller cannot retry the move to re-run the work. Nothing else
        // checks that rule, so a change that started marking here would otherwise go green.
        await Assert.That(await StoredFollowUpPendingAsync(id, cancellationToken)).IsFalse();
    }

    /// <summary>
    /// The mirror of the test above: a handler that succeeds leaves the answer a success, so only a
    /// failure flips it. Without this, a handler that always reported failure would pass.
    /// </summary>
    /// <param name="confirm">Confirm when true, cancel when false.</param>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_transition_whose_follow_up_succeeds_still_reports_success(
        bool confirm,
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var probe = new TransitionFollowUpProbe { Failing = false };
        await using var harness = PlaceOrderHarness.Create(WithTransitionFollowUp(probe));
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);

        var result = await SendAsync(harness, confirm, id, cancellationToken);

        await Assert.That(probe.Deliveries).IsEqualTo(1);
        await Assert.That(result.IsError).IsFalse();
        await Assert.That(await StoredStatusAsync(id, cancellationToken))
            .IsEqualTo(confirm ? OrderStatus.Confirmed : OrderStatus.Cancelled);
    }
}
