using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Catalog.Domain.Entities;

namespace ModularMonolith.Modules.Catalog.Application.Services;

/// <summary>Tells other modules which products are available, with one untracked query for the whole set.</summary>
/// <param name="repository">Supplies the untracked queryable.</param>
public sealed class ProductAvailabilityService(IRepository<Product> repository) : IProductAvailabilityService
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<ProductAvailability>> CheckAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        var held = await repository.GetQueryable()
            .Where(product => productIds.Contains(product.Id))
            .Select(product => new { product.Id, product.Price, product.Status })
            .ToDictionaryAsync(product => product.Id, cancellationToken);

        return [.. productIds.Select(AvailabilityOf)];

        ProductAvailability AvailabilityOf(Guid productId)
        {
            if (!held.TryGetValue(productId, out var product))
            {
                return new ProductAvailability.NotHeld(productId);
            }

            return product.Status == ProductStatus.Active
                ? new ProductAvailability.Available(productId, product.Price.Value)
                : new ProductAvailability.Discontinued(productId);
        }
    }
}
