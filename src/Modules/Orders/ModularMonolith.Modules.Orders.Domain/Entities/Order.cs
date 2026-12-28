using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.Events;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;

namespace ModularMonolith.Modules.Orders.Domain.Entities;

/// <summary>
/// The order aggregate root. It owns its lines, is built only through <see cref="Place"/>, and
/// changes only through named methods.
/// </summary>
public sealed class Order : AggregateRoot
{
    /// <summary>The most lines an order carries.</summary>
    public const int MaxLines = 100;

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

    /// <summary>When the order was placed, in UTC.</summary>
    public DateTimeOffset PlacedOn { get; private set; }

    /// <summary>Where the order stands in its lifecycle.</summary>
    public OrderStatus Status { get; private set; }

    /// <summary>The lines the order carries. Mutation goes through the root.</summary>
    public IReadOnlyCollection<OrderLine> Lines => _lines;

    /// <summary>
    /// Creates an order and records that it was placed, or says every reason why it cannot exist. The
    /// command's validator tells a caller the same reasons earlier; this guards every other path.
    /// </summary>
    /// <param name="lines">The lines the order carries: 1 to <see cref="MaxLines"/>, each for its own product.</param>
    /// <param name="refused">The products that cannot be ordered. They have no price, so they have no line. Empty when all of them can.</param>
    /// <param name="placedOn">When the order was placed.</param>
    /// <returns>The new order, carrying an <see cref="OrderPlaced"/> event, or the reasons it is refused.</returns>
    public static ErrorOr<Order> Place(
        IReadOnlyCollection<OrderLine> lines,
        IReadOnlyCollection<RefusedProduct> refused,
        DateTimeOffset placedOn)
    {
        if (refused.Count > 0)
        {
            return OrderErrors.ProductsCannotBeOrderedFor(refused);
        }

        List<Error> errors = [];
        if (lines.Count == 0)
        {
            errors.Add(OrderErrors.NoLines);
        }

        if (lines.Count > MaxLines)
        {
            errors.Add(OrderErrors.TooManyLines);
        }

        errors.AddRange(lines
            .GroupBy(line => line.ProductId)
            .Where(group => group.Count() > 1)
            .Select(group => OrderErrors.ProductRepeated(group.Key)));

        if (errors.Count > 0)
        {
            return errors;
        }

        var order = new Order(lines, placedOn);

        // The unit of work dispatches this after it commits; see DomainEventDispatchInterceptor.
        order.Raise(new OrderPlaced(order.Id, placedOn, [.. order._lines]));
        return order;
    }

    /// <summary>
    /// Moves an open order to confirmed and records it. A product that can no longer be ordered refuses
    /// the move. A refused move changes nothing and raises nothing.
    /// </summary>
    /// <param name="refused">The order's products that can no longer be ordered. Empty when all of them can.</param>
    /// <param name="occurredOn">When the order was confirmed.</param>
    /// <returns>Success, or the reason the move is refused.</returns>
    public ErrorOr<Success> Confirm(IReadOnlyCollection<RefusedProduct> refused, DateTimeOffset occurredOn)
    {
        if (Status != OrderStatus.Placed)
        {
            return OrderErrors.StateTransitionNotAllowed;
        }

        if (refused.Count > 0)
        {
            return OrderErrors.ProductsCannotBeOrderedFor(refused);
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
