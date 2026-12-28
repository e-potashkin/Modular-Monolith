using ModularMonolith.Modules.Catalog.Application.Common;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Domain.Errors;

namespace ModularMonolith.Modules.Catalog.Application.Commands.DeleteProduct;

/// <summary>
/// Deletes the product: load it, delete it, remove it, save once. <see cref="Product.Delete"/> records
/// what the other modules must hear.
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

        product.Delete(timeProvider.GetUtcNow());
        repository.Remove(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}
