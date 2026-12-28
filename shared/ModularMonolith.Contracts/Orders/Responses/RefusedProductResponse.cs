namespace ModularMonolith.Contracts.Orders.Responses;

/// <summary>
/// One product an order was refused for. A <c>409</c> with the code <c>Orders.ProductsCannotBeOrdered</c>
/// lists them under <c>products</c>.
/// </summary>
/// <param name="ProductId">The product that cannot be ordered.</param>
/// <param name="Reason"><c>notHeld</c> or <c>discontinued</c>.</param>
public sealed record RefusedProductResponse(Guid ProductId, string Reason);
