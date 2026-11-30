using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.Events;

namespace ModularMonolith.Modules.Orders.Domain.Entities;

/// <summary>
/// The order aggregate root. It owns its lines, is built only through <see cref="Place"/>, and
/// changes only through named methods.
/// </summary>
public sealed class Order : AggregateRoot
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
        // The aggregate is the last word on whether an order is well formed. A handler is one
        // caller and the validator guards its request; a domain-event handler, an importer or a
        // test is another caller, and each would otherwise be free to build an order the module
        // says cannot exist. What is guarded here is what is true of an *order* — it is
        // identified by a reference, that reference fits the column, and a line is for at least
        // one item. The arbitrary caps on a *request* (10,000 per line, 100 lines) stay in the
        // validator, which is what spec §5 means by bounds that are not business rules.
        if (string.IsNullOrWhiteSpace(reference))
        {
            return OrderErrors.ReferenceRequired;
        }

        if (reference.Length > ReferenceMaxLength)
        {
            return OrderErrors.ReferenceTooLong;
        }

        if (lines.Count == 0)
        {
            return OrderErrors.NoLines;
        }

        var empty = lines.FirstOrDefault(line => line.Quantity < 1);
        if (empty is not null)
        {
            return OrderErrors.QuantityNotPositiveFor(empty.ProductId);
        }

        // AC-02b as a construction guard, so every stored order holds at most one line per product
        // however it was built. Without it the only refusal is the order-lines composite key, and a
        // handler then has to tell that database error apart from a lost race on the reference.
        var repeated = lines.GroupBy(line => line.ProductId).FirstOrDefault(group => group.Count() > 1);
        if (repeated is not null)
        {
            return OrderErrors.DuplicateProductFor(repeated.Key);
        }

        var order = new Order(reference, lines, placedOn);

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

    /// <summary>
    /// Whether <paramref name="other"/> holds the same products in the same quantities. The order
    /// of the lines does not matter.
    /// </summary>
    /// <param name="other">The lines to compare with this order's.</param>
    /// <returns><c>true</c> when every product has the same total quantity on both sides.</returns>
    public bool HasSameLines(IReadOnlyCollection<OrderLine> other)
    {
        ArgumentNullException.ThrowIfNull(other);

        var mine = Totals(_lines);
        var theirs = Totals(other);

        return mine.Count == theirs.Count
            && mine.All(pair => theirs.TryGetValue(pair.Key, out var quantity) && quantity == pair.Value);
    }

    /// <summary>
    /// Raises <see cref="OrderPlaced"/> again so a retry can re-deliver follow-up work that failed
    /// after the first commit. The dispatcher clears an event before it publishes, so a failed
    /// handler leaves nothing on the aggregate for the retry to find; this puts it back.
    /// </summary>
    public void ReraisePlaced() => Raise(new OrderPlaced(Id, PlacedOn, [.. _lines]));

    /// <summary>Records that a follow-up for this order is owed.</summary>
    public void MarkFollowUpPending() => FollowUpPending = true;

    /// <summary>Records that the owed follow-up was handled.</summary>
    public void ClearFollowUpPending() => FollowUpPending = false;

    private static Dictionary<Guid, int> Totals(IEnumerable<OrderLine> lines) =>
        lines.GroupBy(line => line.ProductId).ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity));
}
