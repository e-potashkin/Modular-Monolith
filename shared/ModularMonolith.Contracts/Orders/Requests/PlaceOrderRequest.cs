namespace ModularMonolith.Contracts.Orders.Requests;

/// <summary>The body of the place request.</summary>
/// <param name="Lines">The lines the order carries.</param>
public sealed record PlaceOrderRequest(IReadOnlyCollection<OrderLineRequest> Lines);
