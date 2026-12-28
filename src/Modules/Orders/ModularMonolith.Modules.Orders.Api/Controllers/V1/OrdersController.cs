using ErrorOr;
using Microsoft.AspNetCore.Authorization;
using ModularMonolith.Contracts.Orders.Requests;
using ModularMonolith.Contracts.Orders.Responses;
using ModularMonolith.Modules.Orders.Application.Commands.CancelOrder;
using ModularMonolith.Modules.Orders.Application.Commands.ConfirmOrder;
using ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;
using ModularMonolith.Modules.Orders.Application.Queries.GetOrder;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.SharedKernel.Api.Controllers;

namespace ModularMonolith.Modules.Orders.Api.Controllers.V1;

/// <summary>
/// The orders endpoints: place, read, confirm and cancel. They sit on the shared base controller,
/// which renders errors in one place, and this controller maps no status code of its own.
///
/// Every endpoint is <see cref="AllowAnonymousAttribute"/> by a deliberate decision: this module
/// is an example, and an example nobody can call teaches nothing. The base controller's
/// [Authorize] is untouched, and a real endpoint inherits the closed default.
/// </summary>
[Route("api/v1/[controller]")]
[AllowAnonymous]
public sealed class OrdersController : ApiController
{
    /// <summary>Places a new order.</summary>
    /// <param name="request">The order to place.</param>
    /// <param name="cancellationToken">Observed while the command runs.</param>
    /// <returns>The identifier of the new order, or the rendered error.</returns>
    [HttpPost]
    public async Task<ActionResult<PlaceOrderResponse>> Place(
        PlaceOrderRequest request,
        CancellationToken cancellationToken)
    {
        // JSON can carry a null line. It goes on as null, so the validator can say which line it is.
        var lines = request.Lines?
            .Select(line => line is null ? null! : new PlaceOrderLine(line.ProductId, line.Quantity))
            .ToArray() ?? [];
        var result = await Sender.Send(new PlaceOrderCommand(lines), cancellationToken);

        return result.Match<ActionResult<PlaceOrderResponse>>(
            id => Created($"{Request.Path}/{id}", new PlaceOrderResponse(id)),
            errors => Problem(ToWire(errors)));
    }

    /// <summary>Reads one order.</summary>
    /// <param name="id">The order's identifier.</param>
    /// <param name="cancellationToken">Observed while the query runs.</param>
    /// <returns>The order, or the rendered error.</returns>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new GetOrderQuery(id), cancellationToken);

        return result.Match<ActionResult<OrderResponse>>(
            order => Ok(ToResponse(order)),
            errors => Problem(errors));
    }

    /// <summary>Confirms an order.</summary>
    /// <param name="id">The order's identifier.</param>
    /// <param name="cancellationToken">Observed while the command runs.</param>
    /// <returns>No content, or the rendered error.</returns>
    [HttpPost("{id:guid}/confirm")]
    public async Task<ActionResult> Confirm(Guid id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new ConfirmOrderCommand(id), cancellationToken);

        return result.Match<ActionResult>(_ => NoContent(), errors => Problem(ToWire(errors)));
    }

    /// <summary>Cancels an order.</summary>
    /// <param name="id">The order's identifier.</param>
    /// <param name="cancellationToken">Observed while the command runs.</param>
    /// <returns>No content, or the rendered error.</returns>
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new CancelOrderCommand(id), cancellationToken);

        return result.Match<ActionResult>(_ => NoContent(), errors => Problem(errors));
    }

    private static OrderResponse ToResponse(OrderDetails order) =>
        new(
            order.Id,
            ToWire(order.Status),
            order.PlacedOn,
            order.Lines.Select(line => new OrderLineResponse(line.ProductId, line.Quantity, line.Price)).ToArray());

    private static string ToWire(OrderStatus status) => status switch
    {
        OrderStatus.Placed => "placed",
        OrderStatus.Confirmed => "confirmed",
        OrderStatus.Cancelled => "cancelled",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown order status."),
    };

    // An error carries its refused products as the domain names them, and the base controller copies
    // the metadata into the answer as it is.
    private static List<Error> ToWire(List<Error> errors) => errors.ConvertAll(error =>
        error.Metadata?.GetValueOrDefault(RefusedProduct.MetadataKey) is IEnumerable<RefusedProduct> refused
            ? Error.Custom(
                error.NumericType,
                error.Code,
                error.Description,
                new Dictionary<string, object> { [RefusedProduct.MetadataKey] = refused.Select(ToResponse).ToArray() })
            : error);

    private static RefusedProductResponse ToResponse(RefusedProduct refused) =>
        new(refused.ProductId, ToWire(refused.Reason));

    private static string ToWire(RefusalReason reason) => reason switch
    {
        RefusalReason.NotHeld => "notHeld",
        RefusalReason.Discontinued => "discontinued",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown refusal reason."),
    };
}
