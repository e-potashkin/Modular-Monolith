namespace ModularMonolith.Modules.Catalog.Application.Queries.ListProducts;

/// <summary>Reads one page of products, active and discontinued alike. It changes nothing.</summary>
/// <param name="Page">The page number. The first page is 1.</param>
/// <param name="PageSize">How many products a page holds: 1 to 100.</param>
public sealed record ListProductsQuery(int Page, int PageSize) : IQuery<ProductPage>;
