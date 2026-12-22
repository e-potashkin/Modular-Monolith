namespace ModularMonolith.Contracts.Orders.Responses;

/// <summary>The body of a successful read response.</summary>
/// <param name="Id">The order's identifier.</param>
/// <param name="Status">The lifecycle state: <c>placed</c>, <c>confirmed</c> or <c>cancelled</c>.</param>
/// <param name="PlacedOn">The moment the system placed the order.</param>
/// <param name="Lines">The order's lines.</param>
public sealed record OrderResponse(
    Guid Id,
    string Status,
    DateTimeOffset PlacedOn,
    IReadOnlyCollection<OrderLineResponse> Lines);
