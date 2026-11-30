namespace ModularMonolith.Contracts.Orders.Requests;

/// <summary>One line of a place request. The wire contract for the orders endpoints is finalised separately.</summary>
/// <param name="ProductId">The product's identifier.</param>
/// <param name="Quantity">How many of the product the order carries.</param>
public sealed record OrderLineRequest(Guid ProductId, int Quantity);
