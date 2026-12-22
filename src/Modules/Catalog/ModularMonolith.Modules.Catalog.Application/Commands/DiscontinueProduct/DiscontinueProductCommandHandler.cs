using ModularMonolith.Modules.Catalog.Application.Persistence;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Domain.Errors;

namespace ModularMonolith.Modules.Catalog.Application.Commands.DiscontinueProduct;

/// <summary>
/// Discontinues the product: load it, move it, save once. One step of the use case lives outside
/// this method: <see cref="PublishProductDiscontinuedHandler"/> tells the other modules after the
/// save commits.
/// </summary>
/// <param name="repository">Reads and stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="timeProvider">Supplies the moment of the change.</param>
public sealed class DiscontinueProductCommandHandler(
    IRepository<Product> repository,
    ICatalogUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<DiscontinueProductCommand>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Success>> Handle(DiscontinueProductCommand request, CancellationToken cancellationToken)
    {
        var product = await repository.GetByIdAsync(request.ProductId, cancellationToken);
        if (product is null)
        {
            return ProductErrors.ProductNotFound;
        }

        var discontinued = product.Discontinue(timeProvider.GetUtcNow());
        if (discontinued.IsError)
        {
            return discontinued;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}
