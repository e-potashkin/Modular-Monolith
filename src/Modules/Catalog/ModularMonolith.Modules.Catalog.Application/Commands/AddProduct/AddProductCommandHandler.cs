using ModularMonolith.Modules.Catalog.Application.Persistence;
using ModularMonolith.Modules.Catalog.Domain.Entities;

namespace ModularMonolith.Modules.Catalog.Application.Commands.AddProduct;

/// <summary>Adds the product: build it through the factory, store it, save once.</summary>
/// <param name="repository">Stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="timeProvider">Supplies the moment of the change.</param>
public sealed class AddProductCommandHandler(
    IRepository<Product> repository,
    ICatalogUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<AddProductCommand, Guid>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Guid>> Handle(AddProductCommand request, CancellationToken cancellationToken)
    {
        var product = Product.Add(request.Name, request.Price, timeProvider.GetUtcNow());
        repository.Add(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return product.Id;
    }
}
