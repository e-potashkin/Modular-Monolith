using ErrorOr;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.Events;

namespace ModularMonolith.Modules.Orders.UnitTests;

/// <summary>
/// The order lifecycle on the aggregate alone: every pair of current state and move. A refused
/// move returns its reason, changes nothing and raises nothing.
/// </summary>
public sealed class OrderLifecycleTests
{
    private static readonly DateTimeOffset PlacedOn = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset MovedOn = new(2026, 11, 28, 9, 0, 0, TimeSpan.FromHours(2));

    [Test]
    public async Task Confirming_an_open_order_moves_it_and_raises_one_confirmed_event()
    {
        var order = OrderIn(OrderStatus.Placed);

        var result = order.Confirm(MovedOn);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(order.Status).IsEqualTo(OrderStatus.Confirmed);
        var confirmed = (OrderConfirmed)order.DomainEvents.Single();
        await Assert.That(confirmed.OrderId).IsEqualTo(order.Id);
        await Assert.That(confirmed.OccurredOn).IsEqualTo(MovedOn);
    }

    [Test]
    public async Task Cancelling_an_open_order_moves_it_and_raises_one_cancelled_event()
    {
        var order = OrderIn(OrderStatus.Placed);

        var result = order.Cancel(MovedOn);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(order.Status).IsEqualTo(OrderStatus.Cancelled);
        var cancelled = (OrderCancelled)order.DomainEvents.Single();
        await Assert.That(cancelled.OrderId).IsEqualTo(order.Id);
        await Assert.That(cancelled.OccurredOn).IsEqualTo(MovedOn);
    }

    [Test]
    [Arguments(OrderStatus.Confirmed, true)]
    [Arguments(OrderStatus.Confirmed, false)]
    [Arguments(OrderStatus.Cancelled, true)]
    [Arguments(OrderStatus.Cancelled, false)]
    public async Task A_final_order_refuses_every_move_with_the_reason_and_changes_nothing(OrderStatus from, bool confirm)
    {
        var order = OrderIn(from);

        ErrorOr<Success> result = confirm ? order.Confirm(MovedOn) : order.Cancel(MovedOn);

        await Assert.That(result.FirstError).IsEqualTo(OrderErrors.StateTransitionNotAllowed);
        await Assert.That(order.Status).IsEqualTo(from);
        await Assert.That(order.DomainEvents).IsEmpty();
    }

    [Test]
    public async Task Status_has_no_public_setter()
    {
        var setter = typeof(Order).GetProperty(nameof(Order.Status))?.SetMethod;

        await Assert.That(setter is null || !setter.IsPublic).IsTrue();
    }

    private static Order OrderIn(OrderStatus status)
    {
        var order = Order.Place([new OrderLine(Guid.CreateVersion7(), 1, FakeProductCatalog.Price)], PlacedOn);
        if (status == OrderStatus.Confirmed)
        {
            order.Confirm(PlacedOn);
        }
        else if (status == OrderStatus.Cancelled)
        {
            order.Cancel(PlacedOn);
        }

        order.ClearDomainEvents();
        return order;
    }
}
