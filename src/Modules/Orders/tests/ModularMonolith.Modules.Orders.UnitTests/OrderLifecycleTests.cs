using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Events;

namespace ModularMonolith.Modules.Orders.UnitTests;

/// <summary>
/// The order lifecycle on the aggregate alone: the guard predicate over every source and target
/// it specifies, and the named moves. A refused move throws nothing, changes nothing and raises
/// nothing, because a business rule does not throw.
/// </summary>
public sealed class OrderLifecycleTests
{
    private static readonly DateTimeOffset PlacedOn = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset MovedOn = new(2026, 11, 28, 9, 0, 0, TimeSpan.FromHours(2));

    [Test]
    public async Task A_placed_order_may_move_to_confirmed()
    {
        await Assert.That(PlacedOrder().IsValidTransition(OrderStatus.Confirmed)).IsTrue();
    }

    [Test]
    public async Task A_placed_order_may_move_to_cancelled()
    {
        await Assert.That(PlacedOrder().IsValidTransition(OrderStatus.Cancelled)).IsTrue();
    }

    [Test]
    public async Task A_placed_order_may_not_move_to_placed()
    {
        await Assert.That(PlacedOrder().IsValidTransition(OrderStatus.Placed)).IsFalse();
    }

    [Test]
    public async Task A_confirmed_order_may_not_move_to_placed()
    {
        await Assert.That(ConfirmedOrder().IsValidTransition(OrderStatus.Placed)).IsFalse();
    }

    [Test]
    public async Task A_confirmed_order_may_not_be_confirmed_again()
    {
        await Assert.That(ConfirmedOrder().IsValidTransition(OrderStatus.Confirmed)).IsFalse();
    }

    [Test]
    public async Task A_confirmed_order_may_not_be_cancelled()
    {
        await Assert.That(ConfirmedOrder().IsValidTransition(OrderStatus.Cancelled)).IsFalse();
    }

    [Test]
    public async Task A_cancelled_order_may_not_move_to_placed()
    {
        await Assert.That(CancelledOrder().IsValidTransition(OrderStatus.Placed)).IsFalse();
    }

    [Test]
    public async Task A_cancelled_order_may_not_be_confirmed()
    {
        await Assert.That(CancelledOrder().IsValidTransition(OrderStatus.Confirmed)).IsFalse();
    }

    [Test]
    public async Task A_cancelled_order_may_not_be_cancelled_again()
    {
        await Assert.That(CancelledOrder().IsValidTransition(OrderStatus.Cancelled)).IsFalse();
    }

    [Test]
    public async Task The_guard_changes_nothing()
    {
        var order = PlacedOrder();

        _ = order.IsValidTransition(OrderStatus.Confirmed);
        _ = order.IsValidTransition(OrderStatus.Cancelled);

        await Assert.That(order.Status).IsEqualTo(OrderStatus.Placed);
        await Assert.That(order.DomainEvents.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Confirm_records_a_placed_order_as_confirmed_and_raises_one_confirmed_event()
    {
        var order = PlacedOrder();

        order.Confirm(MovedOn);

        await Assert.That(order.Status).IsEqualTo(OrderStatus.Confirmed);
        var confirmed = order.DomainEvents.OfType<OrderConfirmed>().Single();
        await Assert.That(confirmed.OrderId).IsEqualTo(order.Id);
        await Assert.That(confirmed.OccurredOn).IsEqualTo(MovedOn);
        await Assert.That(order.DomainEvents.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Cancel_records_a_placed_order_as_cancelled_and_raises_one_cancelled_event()
    {
        var order = PlacedOrder();

        order.Cancel(MovedOn);

        await Assert.That(order.Status).IsEqualTo(OrderStatus.Cancelled);
        var cancelled = order.DomainEvents.OfType<OrderCancelled>().Single();
        await Assert.That(cancelled.OrderId).IsEqualTo(order.Id);
        await Assert.That(cancelled.OccurredOn).IsEqualTo(MovedOn);
        await Assert.That(order.DomainEvents.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Cancel_on_a_confirmed_order_leaves_it_confirmed_raises_nothing_and_does_not_throw()
    {
        var order = ConfirmedOrder();
        var eventsBefore = order.DomainEvents.Count;

        Exception? thrown = Capture(() => order.Cancel(MovedOn));

        await Assert.That(thrown).IsNull();
        await Assert.That(order.Status).IsEqualTo(OrderStatus.Confirmed);
        await Assert.That(order.DomainEvents.Count).IsEqualTo(eventsBefore);
        await Assert.That(order.DomainEvents.OfType<OrderCancelled>().Any()).IsFalse();
    }

    [Test]
    public async Task Confirm_on_a_confirmed_order_leaves_it_confirmed_raises_nothing_and_does_not_throw()
    {
        var order = ConfirmedOrder();
        var eventsBefore = order.DomainEvents.Count;

        Exception? thrown = Capture(() => order.Confirm(MovedOn));

        await Assert.That(thrown).IsNull();
        await Assert.That(order.Status).IsEqualTo(OrderStatus.Confirmed);
        await Assert.That(order.DomainEvents.Count).IsEqualTo(eventsBefore);
    }

    [Test]
    public async Task Confirm_on_a_cancelled_order_leaves_it_cancelled_raises_nothing_and_does_not_throw()
    {
        var order = CancelledOrder();
        var eventsBefore = order.DomainEvents.Count;

        Exception? thrown = Capture(() => order.Confirm(MovedOn));

        await Assert.That(thrown).IsNull();
        await Assert.That(order.Status).IsEqualTo(OrderStatus.Cancelled);
        await Assert.That(order.DomainEvents.Count).IsEqualTo(eventsBefore);
        await Assert.That(order.DomainEvents.OfType<OrderConfirmed>().Any()).IsFalse();
    }

    [Test]
    public async Task Cancel_on_a_cancelled_order_leaves_it_cancelled_raises_nothing_and_does_not_throw()
    {
        var order = CancelledOrder();
        var eventsBefore = order.DomainEvents.Count;

        Exception? thrown = Capture(() => order.Cancel(MovedOn));

        await Assert.That(thrown).IsNull();
        await Assert.That(order.Status).IsEqualTo(OrderStatus.Cancelled);
        await Assert.That(order.DomainEvents.Count).IsEqualTo(eventsBefore);
    }

    [Test]
    public async Task Status_has_no_public_setter()
    {
        var setter = typeof(Order).GetProperty(nameof(Order.Status))?.SetMethod;

        await Assert.That(setter is null || !setter.IsPublic).IsTrue();
    }

    private static Exception? Capture(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private static Order PlacedOrder() =>
        Order.Place("REF-000123", [new OrderLine(Guid.CreateVersion7(), 1)], PlacedOn).Value;

    private static Order ConfirmedOrder()
    {
        var order = PlacedOrder();
        order.Confirm(MovedOn);
        return order;
    }

    private static Order CancelledOrder()
    {
        var order = PlacedOrder();
        order.Cancel(MovedOn);
        return order;
    }
}
