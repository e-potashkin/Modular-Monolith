using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Orders.Application.Common;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;

namespace ModularMonolith.Modules.Orders.Application.Commands.ConfirmOrder;

/// <summary>
/// Confirms the order: load it, ask the Catalog once, move it, save once. A product can be
/// discontinued after the order was placed, so the answer at placement is not enough. The handler
/// brings the Catalog's answer, and the order decides. The price stays the one of the placement.
/// </summary>
/// <param name="productAvailability">Says which products can still be ordered.</param>
/// <param name="repository">Reads and stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="timeProvider">Supplies the moment of the change.</param>
public sealed class ConfirmOrderCommandHandler(
    IProductAvailabilityService productAvailability,
    IRepository<Order> repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<ConfirmOrderCommand>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Success>> Handle(ConfirmOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await repository.GetByIdAsync(request.OrderId, cancellationToken);
        if (order is null)
        {
            return OrderErrors.OrderNotFound;
        }

        var answers = await productAvailability.CheckAsync([.. order.Lines.Select(line => line.ProductId)], cancellationToken);
        var refused = answers.Where(answer => answer is not ProductAvailability.Available).Select(ToRefused).ToArray();

        var confirmed = order.Confirm(refused, timeProvider.GetUtcNow());
        if (confirmed.IsError)
        {
            return confirmed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }

    private static RefusedProduct ToRefused(ProductAvailability answer) => new(
        answer.ProductId,
        answer is ProductAvailability.Discontinued ? RefusedProduct.Discontinued : RefusedProduct.NotHeld);
}
