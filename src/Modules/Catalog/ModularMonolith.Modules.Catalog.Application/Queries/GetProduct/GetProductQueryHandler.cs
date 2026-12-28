using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Catalog.Application.Common;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Domain.Errors;

namespace ModularMonolith.Modules.Catalog.Application.Queries.GetProduct;

/// <summary>Reads one product untracked, selecting only the columns the result carries.</summary>
/// <param name="repository">Supplies the untracked queryable.</param>
public sealed class GetProductQueryHandler(IRepository<Product> repository)
    : IQueryHandler<GetProductQuery, ProductDetails>
{
    /// <inheritdoc />
    public async Task<ErrorOr<ProductDetails>> Handle(GetProductQuery request, CancellationToken cancellationToken)
    {
        var product = await repository.GetQueryable()
            .Where(product => product.Id == request.ProductId)
            .Select(product => new ProductDetails(product.Id, product.Name.Value, product.Price.Value, product.Status))
            .FirstOrDefaultAsync(cancellationToken);

        if (product is null)
        {
            return ProductErrors.ProductNotFound;
        }

        return product;
    }
}
