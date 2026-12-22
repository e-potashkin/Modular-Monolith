using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Catalog.Domain.Entities;

namespace ModularMonolith.Modules.Catalog.Application.ProductCatalog;

/// <summary>Answers other modules about products, with one untracked query for the whole set.</summary>
/// <param name="repository">Supplies the untracked queryable.</param>
public sealed class ProductCatalogReader(IRepository<Product> repository) : IProductCatalog
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<ProductVerdict>> GetVerdictsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        var held = await repository.GetQueryable()
            .Where(product => productIds.Contains(product.Id))
            .Select(product => new { product.Id, product.Price, product.Status })
            .ToDictionaryAsync(product => product.Id, cancellationToken);

        return [.. productIds.Select(VerdictOn)];

        ProductVerdict VerdictOn(Guid productId)
        {
            if (!held.TryGetValue(productId, out var product))
            {
                return new ProductVerdict.NotHeld(productId);
            }

            return product.Status == ProductStatus.Active
                ? new ProductVerdict.CanBeOrdered(productId, product.Price)
                : new ProductVerdict.Discontinued(productId);
        }
    }
}
