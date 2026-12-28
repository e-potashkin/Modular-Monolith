using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Catalog.Application.Common;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Domain.Errors;

namespace ModularMonolith.Modules.Catalog.Application.Commands.AddProduct;

/// <summary>
/// Adds the product: build it through the factory, store it, save once. The database refuses a name
/// that is taken, also between requests that race.
/// </summary>
/// <param name="repository">Stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="timeProvider">Supplies the moment of the change.</param>
public sealed class AddProductCommandHandler(
    IRepository<Product> repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<AddProductCommand, Guid>
{
    // The SQL standard's code for a unique violation. The name is the one unique value a caller sends.
    private const string UniqueViolation = "23505";

    /// <inheritdoc />
    public async Task<ErrorOr<Guid>> Handle(AddProductCommand request, CancellationToken cancellationToken)
    {
        var product = Product.Add(request.Name, request.Price, timeProvider.GetUtcNow());
        repository.Add(product);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is DbException { SqlState: UniqueViolation })
        {
            return ProductErrors.ProductNameTaken;
        }

        return product.Id;
    }
}
