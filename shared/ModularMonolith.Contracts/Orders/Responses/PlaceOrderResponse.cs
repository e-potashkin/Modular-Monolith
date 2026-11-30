namespace ModularMonolith.Contracts.Orders.Responses;

/// <summary>The body of a successful place response.</summary>
/// <param name="Id">The identifier of the new aggregate.</param>
public sealed record PlaceOrderResponse(Guid Id);
