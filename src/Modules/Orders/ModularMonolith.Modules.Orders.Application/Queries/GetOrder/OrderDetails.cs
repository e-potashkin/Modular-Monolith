namespace ModularMonolith.Modules.Orders.Application.Queries.GetOrder;

/// <summary>One order as a query returns it: the facts a caller needs and nothing more.</summary>
/// <param name="Id">The order's identifier.</param>
/// <param name="Status">The lifecycle state: <c>placed</c>, <c>confirmed</c> or <c>cancelled</c>.</param>
/// <param name="PlacedOn">The moment the system placed the order.</param>
/// <param name="Lines">The order's lines.</param>
public sealed record OrderDetails(
    Guid Id,
    string Status,
    DateTimeOffset PlacedOn,
    IReadOnlyCollection<OrderLineDetails> Lines);
