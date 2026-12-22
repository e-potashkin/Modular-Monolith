namespace ModularMonolith.Modules.Orders.Application.Queries.GetOrder;

/// <summary>One line of an order as a query returns it.</summary>
/// <param name="ProductId">The identifier of the product the line orders.</param>
/// <param name="Quantity">How many units the line orders.</param>
/// <param name="Price">The price of one unit when the order was placed.</param>
public sealed record OrderLineDetails(Guid ProductId, int Quantity, decimal Price);
