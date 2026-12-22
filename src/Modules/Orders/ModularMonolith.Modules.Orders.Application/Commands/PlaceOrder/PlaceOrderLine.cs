namespace ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;

/// <summary>One line the caller asks for. It has no price: the Catalog supplies that.</summary>
/// <param name="ProductId">The product to order.</param>
/// <param name="Quantity">How many of the product to order: between 1 and 10,000.</param>
public sealed record PlaceOrderLine(Guid ProductId, int Quantity);
