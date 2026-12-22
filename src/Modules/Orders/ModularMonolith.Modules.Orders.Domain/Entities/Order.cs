using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.Events;

namespace ModularMonolith.Modules.Orders.Domain.Entities;

/// <summary>
/// The order aggregate root. It owns its lines, is built only through <see cref="Place"/>, and
/// changes only through named methods.
/// </summary>
public sealed class Order : AggregateRoot
{
    private readonly List<OrderLine> _lines = [];

    private Order(IReadOnlyCollection<OrderLine> lines, DateTimeOffset placedOn)
    {
        PlacedOn = placedOn;
        Status = OrderStatus.Placed;
        _lines.AddRange(lines);
    }

    // Required by EF Core when it materialises a stored row.
    private Order()
    {
    }

    /// <summary>When the order was placed. The value keeps its offset.</summary>
    public DateTimeOffset PlacedOn { get; private set; }

    /// <summary>Where the order stands in its lifecycle.</summary>
    public OrderStatus Status { get; private set; }

    /// <summary>The lines the order carries. Mutation goes through the root.</summary>
    public IReadOnlyCollection<OrderLine> Lines => _lines;

    /// <summary>Creates an order and records that it was placed.</summary>
    /// <param name="lines">The lines the order carries. At least one is required.</param>
    /// <param name="placedOn">When the order was placed.</param>
    /// <returns>The new order carrying an <see cref="OrderPlaced"/> event, or a validation error when there are no lines.</returns>
    public static ErrorOr<Order> Place(IReadOnlyCollection<OrderLine> lines, DateTimeOffset placedOn)
    {
        if (lines.Count == 0)
        {
            return OrderErrors.NoLines;
        }

        var empty = lines.FirstOrDefault(line => line.Quantity < 1);
        if (empty is not null)
        {
            return OrderErrors.QuantityNotPositiveFor(empty.ProductId);
        }

        // Every stored order holds at most one line per product, however it was built.
        var repeated = lines.GroupBy(line => line.ProductId).FirstOrDefault(group => group.Count() > 1);
        if (repeated is not null)
        {
            return OrderErrors.DuplicateProductFor(repeated.Key);
        }

        var order = new Order(lines, placedOn);

        // The unit of work dispatches this after it commits; see DomainEventDispatchInterceptor.
        order.Raise(new OrderPlaced(order.Id, placedOn, [.. order._lines]));
        return order;
    }

    /// <summary>
    /// Whether the order may move from its current status to <paramref name="target"/>. Only the
    /// moves listed here are permitted; every other pair, including a move to the current status,
    /// is refused. Confirmed and cancelled are final.
    /// </summary>
    /// <param name="target">The status the order would move to.</param>
    /// <returns><c>true</c> when the move is permitted; otherwise <c>false</c>.</returns>
    public bool IsValidTransition(OrderStatus target) => (Status, target) switch
    {
        (OrderStatus.Placed, OrderStatus.Confirmed) => true,
        (OrderStatus.Placed, OrderStatus.Cancelled) => true,
        _ => false,
    };

    /// <summary>Moves the order to confirmed and records it. A refused move changes nothing and raises nothing.</summary>
    /// <param name="occurredOn">When the order was confirmed.</param>
    public void Confirm(DateTimeOffset occurredOn)
    {
        if (!IsValidTransition(OrderStatus.Confirmed))
        {
            return;
        }

        Status = OrderStatus.Confirmed;
        Raise(new OrderConfirmed(Id, occurredOn));
    }

    /// <summary>Moves the order to cancelled and records it. A refused move changes nothing and raises nothing.</summary>
    /// <param name="occurredOn">When the order was cancelled.</param>
    public void Cancel(DateTimeOffset occurredOn)
    {
        if (!IsValidTransition(OrderStatus.Cancelled))
        {
            return;
        }

        Status = OrderStatus.Cancelled;
        Raise(new OrderCancelled(Id, occurredOn));
    }
}
