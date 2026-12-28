using ErrorOr;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.Events;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;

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

        var result = order.Confirm([], MovedOn);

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

        ErrorOr<Success> result = confirm ? order.Confirm([], MovedOn) : order.Cancel(MovedOn);

        await Assert.That(result.FirstError).IsEqualTo(OrderErrors.StateTransitionNotAllowed);
        await Assert.That(order.Status).IsEqualTo(from);
        await Assert.That(order.DomainEvents).IsEmpty();
    }

    [Test]
    public async Task Confirming_names_every_product_that_can_no_longer_be_ordered_and_changes_nothing()
    {
        var order = OrderIn(OrderStatus.Placed);
        RefusedProduct[] refused =
        [
            new(Guid.CreateVersion7(), RefusedProduct.Discontinued),
            new(Guid.CreateVersion7(), RefusedProduct.NotHeld),
        ];

        var result = order.Confirm(refused, MovedOn);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Code).IsEqualTo(OrderErrors.ProductsCannotBeOrdered.Code);
        await Assert.That((IEnumerable<RefusedProduct>)result.FirstError.Metadata!["products"]).IsEquivalentTo(refused);
        await Assert.That(order.Status).IsEqualTo(OrderStatus.Placed);
        await Assert.That(order.DomainEvents).IsEmpty();
    }

    [Test]
    public async Task A_final_order_refuses_with_its_status_before_its_products()
    {
        var order = OrderIn(OrderStatus.Cancelled);

        var result = order.Confirm([new RefusedProduct(Guid.CreateVersion7(), RefusedProduct.Discontinued)], MovedOn);

        await Assert.That(result.FirstError).IsEqualTo(OrderErrors.StateTransitionNotAllowed);
    }

    [Test]
    public async Task Status_has_no_public_setter()
    {
        var setter = typeof(Order).GetProperty(nameof(Order.Status))?.SetMethod;

        await Assert.That(setter is null || !setter.IsPublic).IsTrue();
    }

    private static Order OrderIn(OrderStatus status)
    {
        var order = Order.Place([OrderLine.Create(Guid.CreateVersion7(), Quantity.Create(1).Value, FakeProductAvailabilityService.Price).Value], [], PlacedOn).Value;
        if (status == OrderStatus.Confirmed)
        {
            order.Confirm([], PlacedOn);
        }
        else if (status == OrderStatus.Cancelled)
        {
            order.Cancel(PlacedOn);
        }

        order.ClearDomainEvents();
        return order;
    }
}
