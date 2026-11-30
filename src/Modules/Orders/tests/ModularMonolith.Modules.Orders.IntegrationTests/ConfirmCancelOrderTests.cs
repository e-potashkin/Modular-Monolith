using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModularMonolith.Modules.Orders.Application.Commands.CancelOrder;
using ModularMonolith.Modules.Orders.Application.Commands.ConfirmOrder;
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

    // UNSPECIFIED: no acceptance criterion says what a transition does when a domain-event handler
    // fails AFTER the commit. The epic leaves it to `specify`. This test CHARACTERISES what the code
    // does today (the transition stays committed and the order carries no mark); it is current
    // behaviour, not a requirement, and it must be rewritten or deleted when the decision is made.
    // It deliberately does not pin the result the caller receives.
    [Test]
    [Arguments(true)]
    public async Task Current_behaviour_not_a_requirement_a_failing_follow_up_after_a_transition_leaves_it_committed_and_unmarked(
        bool confirm,
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var probe = new ConfirmedProbe();
        await using var harness = PlaceOrderHarness.Create(services =>
        {
            services.AddSingleton(probe);
            services.AddScoped<MediatR.INotificationHandler<DomainEventNotification<OrderConfirmed>>, RecordingOrderConfirmedHandler>();
        });
        var id = await SeedAsync(OrderStatus.Placed, cancellationToken);

        await SendAsync(harness, confirm, id, cancellationToken);

        var stored = (await PlaceOrderHarness.StoredAsync(cancellationToken)).Single();
        await Assert.That(probe.Deliveries).IsEqualTo(1);
        await Assert.That(stored.Status).IsEqualTo(OrderStatus.Confirmed);
        await Assert.That(stored.FollowUpPending).IsFalse();
    }
}
