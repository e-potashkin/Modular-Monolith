namespace ModularMonolith.Contracts.Catalog.Responses;

/// <summary>The body of the answer to a product that was added.</summary>
/// <param name="Id">The new product's identifier.</param>
public sealed record AddProductResponse(Guid Id);
