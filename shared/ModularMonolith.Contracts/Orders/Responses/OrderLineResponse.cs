namespace ModularMonolith.Contracts.Orders.Responses;

/// <summary>One line of an order as the read response returns it.</summary>
/// <param name="ProductId">The product's identifier.</param>
/// <param name="Quantity">How many of the product the order carries.</param>
public sealed record OrderLineResponse(Guid ProductId, int Quantity);
