using ModularMonolith.Modules.Catalog.Application.Queries.Common;

namespace ModularMonolith.Modules.Catalog.Application.Queries.GetProduct;

/// <summary>Reads one product by its identifier. It changes nothing.</summary>
/// <param name="ProductId">The product to read.</param>
public sealed record GetProductQuery(Guid ProductId) : IQuery<ProductDetails>;
