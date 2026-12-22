using System.Text.Json.Serialization;

namespace ModularMonolith.Contracts.Catalog.Requests;

/// <summary>The body of the request that adds a product.</summary>
/// <param name="Name">The product's name: 1 to 200 characters, not blank. Two products may share one.</param>
/// <param name="Price">The price of one unit. Required, and not negative: a missing price is refused rather than read as 0.</param>
public sealed record AddProductRequest(string Name, [property: JsonRequired] decimal Price);
