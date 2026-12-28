using ModularMonolith.Modules.Orders.Domain.ValueObjects;

namespace ModularMonolith.Modules.Orders.Domain.Entities;

/// <summary>One line of an order. Two lines with the same content are equal.</summary>
/// <param name="ProductId">The product's identifier in the Catalog.</param>
/// <param name="Quantity">How many of the product the order carries.</param>
/// <param name="Price">The price of one unit when the order was placed. It never changes afterwards.</param>
public sealed record OrderLine(Guid ProductId, Quantity Quantity, decimal Price);
