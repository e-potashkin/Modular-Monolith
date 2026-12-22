using ModularMonolith.Modules.Catalog.Domain.Entities;

namespace ModularMonolith.Modules.Catalog.Application.Queries.Common;

/// <summary>One product as a query returns it.</summary>
/// <param name="Id">The product's identifier.</param>
/// <param name="Name">The product's name.</param>
/// <param name="Price">The price of one unit.</param>
/// <param name="Status">Whether the product can still be ordered.</param>
public sealed record ProductDetails(Guid Id, string Name, decimal Price, ProductStatus Status);
