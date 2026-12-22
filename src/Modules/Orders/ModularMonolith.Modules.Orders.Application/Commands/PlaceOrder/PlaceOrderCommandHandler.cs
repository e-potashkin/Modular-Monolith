using ModularMonolith.Modules.Orders.Application.Persistence;
using ModularMonolith.Modules.Orders.Domain.Entities;

namespace ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;

/// <summary>
/// Places the order: build it through the factory, store it, save once. It is not safe to retry:
/// the same command sent twice stores two orders.
/// </summary>
/// <param name="repository">Stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="timeProvider">Supplies the placement moment, which is the system's and never the caller's.</param>
public sealed class PlaceOrderCommandHandler(
    IRepository<Order> repository,
    IOrdersUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<PlaceOrderCommand, Guid>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Guid>> Handle(PlaceOrderCommand request, CancellationToken cancellationToken)
    {
        var order = Order.Place(request.Lines, timeProvider.GetUtcNow());
        if (order.IsError)
        {
            return order.Errors;
        }

        repository.Add(order.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return order.Value.Id;
    }
}
