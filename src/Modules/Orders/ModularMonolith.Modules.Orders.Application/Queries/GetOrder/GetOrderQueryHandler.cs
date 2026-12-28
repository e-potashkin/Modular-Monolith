using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;

namespace ModularMonolith.Modules.Orders.Application.Queries.GetOrder;

/// <summary>
/// Reads one order untracked and projects it before anything materialises, so the database selects
/// only the columns the result carries.
/// </summary>
/// <param name="repository">Supplies the untracked queryable.</param>
public sealed class GetOrderQueryHandler(IRepository<Order> repository)
    : IQueryHandler<GetOrderQuery, OrderDetails>
{
    /// <inheritdoc />
    public async Task<ErrorOr<OrderDetails>> Handle(GetOrderQuery request, CancellationToken cancellationToken)
    {
        var order = await repository.GetQueryable()
            .Where(order => order.Id == request.OrderId)
            .Select(order => new OrderDetails(
                order.Id,
                order.Status,
                order.PlacedOn,
                order.Lines
                    .Select(line => new OrderLineDetails(line.ProductId, line.Quantity.Value, line.Price))
                    .ToList()))
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
        {
            return OrderErrors.OrderNotFound;
        }

        return order;
    }
}
