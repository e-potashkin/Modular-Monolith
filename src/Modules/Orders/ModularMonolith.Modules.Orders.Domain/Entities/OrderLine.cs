namespace ModularMonolith.Modules.Orders.Domain.Entities;

/// <summary>One line of an order: a product and how many of it. Two lines with the same content are equal.</summary>
/// <param name="ProductId">The product's identifier. The module records it as given and resolves it against nothing.</param>
/// <param name="Quantity">How many of the product the order carries.</param>
public sealed record OrderLine(Guid ProductId, int Quantity);
