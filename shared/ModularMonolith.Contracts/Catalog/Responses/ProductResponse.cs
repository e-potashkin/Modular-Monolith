namespace ModularMonolith.Contracts.Catalog.Responses;

/// <summary>One product as a read returns it.</summary>
/// <param name="Id">The product's identifier.</param>
/// <param name="Name">The product's name.</param>
/// <param name="Price">The price of one unit. It never changes.</param>
/// <param name="Status">The product status: <c>active</c> or <c>discontinued</c>.</param>
public sealed record ProductResponse(Guid Id, string Name, decimal Price, string Status);
