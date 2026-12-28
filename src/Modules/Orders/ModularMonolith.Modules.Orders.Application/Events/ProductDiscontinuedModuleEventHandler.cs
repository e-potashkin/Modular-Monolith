using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Orders.Application.Common;
using ModularMonolith.Modules.Orders.Domain.Entities;

namespace ModularMonolith.Modules.Orders.Application.Events;

/// <summary>
/// Cancels every open order that carries a discontinued product, all of them in one save or none.
/// A second delivery finds no open order and changes nothing. A failure is logged by the event
/// bus's reader and is not retried.
/// </summary>
/// <param name="repository">Reads the open orders.</param>
/// <param name="unitOfWork">Commits the changes and dispatches the raised events.</param>
/// <param name="timeProvider">Supplies the moment of the cancellation.</param>
public sealed class ProductDiscontinuedModuleEventHandler(
    IRepository<Order> repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : IModuleEventHandler<ProductDiscontinuedModuleEvent>
{
    /// <inheritdoc />
    public async Task HandleAsync(ProductDiscontinuedModuleEvent moduleEvent, CancellationToken cancellationToken)
    {
        var orders = await repository.GetTrackingQueryable()
            .Where(order => order.Status == OrderStatus.Placed
                && order.Lines.Any(line => line.ProductId == moduleEvent.ProductId))
            .ToListAsync(cancellationToken);

        foreach (var order in orders)
        {
            // The query loads open orders only, so the move is never refused.
            _ = order.Cancel(timeProvider.GetUtcNow());
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
