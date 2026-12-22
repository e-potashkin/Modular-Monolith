using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Orders.Application.Common;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;

namespace ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;

/// <summary>Places the order: ask the Catalog once, price the lines, store the order, save once.</summary>
/// <param name="catalog">Says which products can be ordered, and at what price.</param>
/// <param name="repository">Stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="timeProvider">Supplies the placement moment, which is the system's and never the caller's.</param>
public sealed class PlaceOrderCommandHandler(
    IProductCatalog catalog,
    IRepository<Order> repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<PlaceOrderCommand, Guid>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Guid>> Handle(PlaceOrderCommand request, CancellationToken cancellationToken)
    {
        var verdicts = await catalog.GetVerdictsAsync([.. request.Lines.Select(line => line.ProductId)], cancellationToken);

        var refused = verdicts.Where(verdict => verdict is not ProductVerdict.CanBeOrdered).Select(ToRefused).ToArray();
        if (refused.Length > 0)
        {
            return OrderErrors.ProductsCannotBeOrderedFor(refused);
        }

        var prices = verdicts.OfType<ProductVerdict.CanBeOrdered>().ToDictionary(v => v.ProductId, v => v.Price);
        var lines = request.Lines.Select(line => new OrderLine(line.ProductId, line.Quantity, prices[line.ProductId]));
        var order = Order.Place([.. lines], timeProvider.GetUtcNow());

        repository.Add(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return order.Id;
    }

    private static RefusedProduct ToRefused(ProductVerdict verdict) => new(
        verdict.ProductId,
        verdict is ProductVerdict.Discontinued ? RefusedProduct.Discontinued : RefusedProduct.NotHeld);
}
