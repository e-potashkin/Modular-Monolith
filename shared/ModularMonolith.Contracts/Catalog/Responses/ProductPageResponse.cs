namespace ModularMonolith.Contracts.Catalog.Responses;

/// <summary>One page of products.</summary>
/// <param name="Items">The page's products. Empty when the page is past the last one.</param>
/// <param name="Total">The number of all products, active and discontinued.</param>
public sealed record ProductPageResponse(IReadOnlyCollection<ProductResponse> Items, int Total);
