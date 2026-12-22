namespace ModularMonolith.Contracts.Catalog.Requests;

/// <summary>The body of the request that adds a product.</summary>
/// <param name="Name">The product's name: 1 to 200 characters, not blank. Two products may share one.</param>
/// <param name="Price">The price of one unit. It must not be negative.</param>
public sealed record AddProductRequest(string Name, decimal Price);
