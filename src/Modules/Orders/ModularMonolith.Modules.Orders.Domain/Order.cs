using ErrorOr;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.Modules.Orders.Domain;

/// <summary>
/// The order aggregate root. It owns its lines, is built only through <see cref="Place"/>, and
/// changes only through named methods.
/// </summary>
public class Order : AggregateRoot
{
    /// <summary>The longest reference the module accepts.</summary>
    public const int ReferenceMaxLength = 64;

    private readonly List<OrderLine> _lines = [];

    private Order(string reference, IReadOnlyCollection<OrderLine> lines, DateTimeOffset placedOn)
    {
        Reference = reference;
        PlacedOn = placedOn;
        Status = OrderStatus.Placed;
        _lines.AddRange(lines);
    }

    // Required by EF Core when it materialises a stored row.
    private Order()
    {
        Reference = string.Empty;
    }

    /// <summary>The caller's reference for this order.</summary>
    public string Reference { get; private set; }

    /// <summary>When the order was placed. The value keeps its offset.</summary>
    public DateTimeOffset PlacedOn { get; private set; }

    /// <summary>Where the order stands in its lifecycle.</summary>
    public OrderStatus Status { get; private set; }

    /// <summary>Whether a follow-up for this order is still owed.</summary>
    public bool FollowUpPending { get; private set; }

    /// <summary>The lines the order carries. Mutation goes through the root.</summary>
    public IReadOnlyCollection<OrderLine> Lines => _lines;

    /// <summary>Creates an order and records that it was placed.</summary>
    /// <param name="reference">The caller's reference.</param>
    /// <param name="lines">The lines the order carries. At least one is required.</param>
    /// <param name="placedOn">When the order was placed.</param>
    /// <returns>The new order carrying an <see cref="OrderPlaced"/> event, or a validation error when there are no lines.</returns>
    public static ErrorOr<Order> Place(string reference, IReadOnlyCollection<OrderLine> lines, DateTimeOffset placedOn)
    {
        if (lines.Count == 0)
        {
            return Error.Validation(
                code: "Order.NoLines",
                description: "An order needs at least one order line.");
        }

        var order = new Order(reference, lines, placedOn);

        // Nothing dispatches the event yet: the shared kernel has no dispatcher, so it accumulates.
        order.Raise(new OrderPlaced(order.Id, placedOn, [.. order._lines]));
        return order;
    }

    /// <summary>Records that a follow-up for this order is owed.</summary>
    public void MarkFollowUpPending() => FollowUpPending = true;

    /// <summary>Records that the owed follow-up was handled.</summary>
    public void ClearFollowUpPending() => FollowUpPending = false;
}
