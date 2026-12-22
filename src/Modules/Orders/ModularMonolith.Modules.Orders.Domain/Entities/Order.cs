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

    /// <summary>
    /// Creates an order and records that it was placed. The factory checks nothing: the command's
    /// validator guards the shape of the lines before this runs.
    /// </summary>
    /// <param name="lines">The lines the order carries.</param>
    /// <param name="placedOn">When the order was placed.</param>
    /// <returns>The new order, carrying an <see cref="OrderPlaced"/> event.</returns>
    public static Order Place(IReadOnlyCollection<OrderLine> lines, DateTimeOffset placedOn)
    {
        var order = new Order(lines, placedOn);

        // The unit of work dispatches this after it commits; see DomainEventDispatchInterceptor.
        order.Raise(new OrderPlaced(order.Id, placedOn, [.. order._lines]));
        return order;
    }

    /// <summary>Moves an open order to confirmed and records it. A refused move changes nothing and raises nothing.</summary>
    /// <param name="occurredOn">When the order was confirmed.</param>
    /// <returns>Success, or the reason the move is refused.</returns>
    public ErrorOr<Success> Confirm(DateTimeOffset occurredOn)
    {
        if (Status != OrderStatus.Placed)
        {
            return OrderErrors.StateTransitionNotAllowed;
        }

        Status = OrderStatus.Confirmed;
        Raise(new OrderConfirmed(Id, occurredOn));
        return Result.Success;
    }

    /// <summary>Moves an open order to cancelled and records it. A refused move changes nothing and raises nothing.</summary>
    /// <param name="occurredOn">When the order was cancelled.</param>
    /// <returns>Success, or the reason the move is refused.</returns>
    public ErrorOr<Success> Cancel(DateTimeOffset occurredOn)
    {
        if (Status != OrderStatus.Placed)
        {
            return OrderErrors.StateTransitionNotAllowed;
        }

        Status = OrderStatus.Cancelled;
        Raise(new OrderCancelled(Id, occurredOn));
        return Result.Success;
    }
}
