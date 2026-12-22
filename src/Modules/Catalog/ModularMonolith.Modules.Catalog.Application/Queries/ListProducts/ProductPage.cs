using ModularMonolith.Modules.Catalog.Application.Queries.Common;

namespace ModularMonolith.Modules.Catalog.Application.Queries.ListProducts;

/// <summary>One page of products.</summary>
/// <param name="Items">The page's products. Empty when the page is past the last one.</param>
/// <param name="Total">The number of all products, on every page.</param>
public sealed record ProductPage(IReadOnlyCollection<ProductDetails> Items, int Total);
