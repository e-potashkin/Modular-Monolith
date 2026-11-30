using ErrorOr;
using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Application.Persistence;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

namespace ModularMonolith.Modules.Orders.Application.Queries.GetOrder;

/// <summary>
/// Reads one order untracked and projects it before anything materialises, so the database selects
/// only the columns the result carries. The status is mapped to its wire string here, after the
/// query, so the SQL stays a plain column read and the host needs no enum converter.
/// </summary>
/// <param name="repository">Supplies the untracked queryable.</param>
public sealed class GetOrderQueryHandler(IRepository<Aggregate> repository)
    : IQueryHandler<GetOrderQuery, OrderDetails>
{
    /// <inheritdoc />
    public async Task<ErrorOr<OrderDetails>> Handle(GetOrderQuery request, CancellationToken cancellationToken)
    {
        var row = await repository.GetQueryable()
            .Where(order => order.Id == request.OrderId)
            .Select(order => new
            {
                order.Id,
                order.Reference,
                order.Status,
                order.PlacedOn,
                order.FollowUpPending,
                Lines = order.Lines
                    .Select(line => new OrderLineDetails(line.ProductId, line.Quantity))
                    .ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return OrderErrors.OrderNotFound;
        }

        return new OrderDetails(row.Id, row.Reference, ToWire(row.Status), row.PlacedOn, row.FollowUpPending, row.Lines);
    }

    private static string ToWire(OrderStatus status) => status switch
    {
        OrderStatus.Placed => "placed",
        OrderStatus.Confirmed => "confirmed",
        OrderStatus.Cancelled => "cancelled",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown order status."),
    };
}
