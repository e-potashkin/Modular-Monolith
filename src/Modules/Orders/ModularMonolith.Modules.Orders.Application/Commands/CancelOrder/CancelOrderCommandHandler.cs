using ModularMonolith.Modules.Orders.Application.Persistence;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;

namespace ModularMonolith.Modules.Orders.Application.Commands.CancelOrder;

/// <summary>
/// Cancels the order: load it, move it, save once.
/// <see cref="ConfirmOrder.ConfirmOrderCommandHandler"/> repeats these steps on purpose, so each handler
/// reads top to bottom with no base class to open.
/// </summary>
/// <param name="repository">Reads and stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="timeProvider">Supplies the moment of the change.</param>
public sealed class CancelOrderCommandHandler(
    IRepository<Order> repository,
    IOrdersUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<CancelOrderCommand>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Success>> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await repository.GetByIdAsync(request.OrderId, cancellationToken);
        if (order is null)
        {
            return OrderErrors.OrderNotFound;
        }

        var cancelled = order.Cancel(timeProvider.GetUtcNow());
        if (cancelled.IsError)
        {
            return cancelled;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}
