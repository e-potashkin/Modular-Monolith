namespace ModularMonolith.Contracts.Orders.Requests;

/// <summary>The body of the place request.</summary>
/// <param name="Reference">The caller's reference.</param>
/// <param name="Lines">The lines the order carries.</param>
public sealed record PlaceOrderRequest(string Reference, IReadOnlyCollection<OrderLineRequest> Lines);
