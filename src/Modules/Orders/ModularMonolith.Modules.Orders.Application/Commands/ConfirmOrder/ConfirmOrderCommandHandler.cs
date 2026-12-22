using ModularMonolith.Modules.Orders.Application.Persistence;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;

namespace ModularMonolith.Modules.Orders.Application.Commands.ConfirmOrder;

/// <summary>
/// Confirms the order: load it, move it, save once.
/// <see cref="CancelOrder.CancelOrderCommandHandler"/> repeats these steps on purpose, so each handler
/// reads top to bottom with no base class to open.
/// </summary>
/// <param name="repository">Reads and stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="timeProvider">Supplies the moment of the change.</param>
public sealed class ConfirmOrderCommandHandler(
    IRepository<Order> repository,
    IOrdersUnitOfWork unitOfWork,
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

        var confirmed = order.Confirm(timeProvider.GetUtcNow());
        if (confirmed.IsError)
        {
            return confirmed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}
