using ModularMonolith.Modules.Catalog.Application.Common;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Domain.Errors;

namespace ModularMonolith.Modules.Catalog.Application.Commands.DeleteProduct;

/// <summary>
/// Deletes the product: load it, discontinue it, remove it, save once. Discontinuing first tells
/// the other modules that the product can no longer be ordered.
/// </summary>
/// <param name="repository">Reads and removes the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="timeProvider">Supplies the moment of the change.</param>
public sealed class DeleteProductCommandHandler(
    IRepository<Product> repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<DeleteProductCommand>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Success>> Handle(DeleteProductCommand request, CancellationToken cancellationToken)
    {
        var product = await repository.GetByIdAsync(request.ProductId, cancellationToken);
        if (product is null)
        {
            return ProductErrors.ProductNotFound;
        }

        // A product that is discontinued already refuses the move and raises nothing: the other
        // modules were told then.
        _ = product.Discontinue(timeProvider.GetUtcNow());
        repository.Remove(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}
