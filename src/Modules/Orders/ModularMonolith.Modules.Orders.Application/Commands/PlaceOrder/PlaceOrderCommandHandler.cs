using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Orders.Application.Common;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;

namespace ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;

/// <summary>
/// Places the order: ask the Catalog once, price the lines, build the order, save once. The handler
/// brings the Catalog's answer, and the order decides.
/// </summary>
/// <param name="productAvailability">Says which products can be ordered, and at what price.</param>
/// <param name="repository">Stores the aggregate.</param>
/// <param name="unitOfWork">Commits the change and dispatches the raised events.</param>
/// <param name="timeProvider">Supplies the placement moment, which is the system's and never the caller's.</param>
public sealed class PlaceOrderCommandHandler(
    IProductAvailabilityService productAvailability,
    IRepository<Order> repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<PlaceOrderCommand, Guid>
{
    /// <inheritdoc />
    public async Task<ErrorOr<Guid>> Handle(PlaceOrderCommand request, CancellationToken cancellationToken)
    {
        var answers = await productAvailability.CheckAsync([.. request.Lines.Select(line => line.ProductId).Distinct()], cancellationToken);
        var refused = answers.Where(answer => answer is not ProductAvailability.Available).Select(ToRefused).ToArray();
        var prices = answers.OfType<ProductAvailability.Available>().ToDictionary(answer => answer.ProductId, answer => answer.Price);

        // A refused product has no price, so it gets no line. The order receives it as refused.
        var lines = new List<OrderLine>();
        foreach (var requested in request.Lines.Where(line => prices.ContainsKey(line.ProductId)))
        {
            var line = Quantity.Create(requested.Quantity)
                .Then(quantity => OrderLine.Create(requested.ProductId, quantity, prices[requested.ProductId]));
            if (line.IsError)
            {
                return line.Errors;
            }

            lines.Add(line.Value);
        }

        var order = Order.Place(lines, refused, timeProvider.GetUtcNow());
        if (order.IsError)
        {
            return order.Errors;
        }

        repository.Add(order.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return order.Value.Id;
    }

    private static RefusedProduct ToRefused(ProductAvailability answer) => new(
        answer.ProductId,
        answer is ProductAvailability.Discontinued ? RefusedProduct.Discontinued : RefusedProduct.NotHeld);
}
