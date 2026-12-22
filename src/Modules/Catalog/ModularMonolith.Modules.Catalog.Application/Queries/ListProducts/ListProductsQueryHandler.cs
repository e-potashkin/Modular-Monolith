using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Catalog.Application.Queries.Common;
using ModularMonolith.Modules.Catalog.Domain.Entities;

namespace ModularMonolith.Modules.Catalog.Application.Queries.ListProducts;

/// <summary>Counts all products, then reads one page ordered by name and then by identifier.</summary>
/// <param name="repository">Supplies the untracked queryable.</param>
public sealed class ListProductsQueryHandler(IRepository<Product> repository)
    : IQueryHandler<ListProductsQuery, ProductPage>
{
    /// <inheritdoc />
    public async Task<ErrorOr<ProductPage>> Handle(ListProductsQuery request, CancellationToken cancellationToken)
    {
        var total = await repository.GetQueryable().CountAsync(cancellationToken);

        // Counted as a long: a large page number times the page size does not fit an int.
        var skipped = (request.Page - 1L) * request.PageSize;
        if (skipped >= total)
        {
            return new ProductPage([], total);
        }

        // The identifier breaks the tie between two products that share a name.
        var items = await repository.GetQueryable()
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Id)
            .Skip((int)skipped)
            .Take(request.PageSize)
            .Select(product => new ProductDetails(product.Id, product.Name, product.Price, product.Status))
            .ToListAsync(cancellationToken);

        return new ProductPage(items, total);
    }
}
