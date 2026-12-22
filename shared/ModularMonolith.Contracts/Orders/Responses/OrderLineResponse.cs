namespace ModularMonolith.Contracts.Orders.Responses;

/// <summary>One line of an order as the read response returns it.</summary>
/// <param name="ProductId">The product's identifier.</param>
/// <param name="Quantity">How many of the product the order carries.</param>
/// <param name="Price">The price of one unit when the order was placed.</param>
public sealed record OrderLineResponse(Guid ProductId, int Quantity, decimal Price);
