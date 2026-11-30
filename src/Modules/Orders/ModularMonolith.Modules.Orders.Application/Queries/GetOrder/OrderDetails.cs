namespace ModularMonolith.Modules.Orders.Application.Queries.GetOrder;

/// <summary>One order as a query returns it: the facts a caller needs and nothing more.</summary>
/// <param name="Id">The order's identifier.</param>
/// <param name="Reference">The caller's reference for the order.</param>
/// <param name="Status">The lifecycle state: <c>placed</c>, <c>confirmed</c> or <c>cancelled</c>.</param>
/// <param name="PlacedOn">The moment the system placed the order.</param>
/// <param name="FollowUpPending">Whether the order's follow-up work is still unfinished.</param>
/// <param name="Lines">The order's lines.</param>
public sealed record OrderDetails(
    Guid Id,
    string Reference,
    string Status,
    DateTimeOffset PlacedOn,
    bool FollowUpPending,
    IReadOnlyCollection<OrderLineDetails> Lines);
