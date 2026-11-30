using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModularMonolith.Contracts.Orders.Requests;
using ModularMonolith.Contracts.Orders.Responses;
using ModularMonolith.Modules.Orders.Application;
using ModularMonolith.Modules.Orders.Domain;
using ModularMonolith.SharedKernel.Api.Controllers;

namespace ModularMonolith.Modules.Orders.Api;

/// <summary>
/// The example endpoint. It sits on the shared base controller, which renders errors in one
/// place, and it maps no status code of its own.
///
/// It is deliberately <see cref="AllowAnonymousAttribute"/>: the skeleton supplies no
/// authentication scheme, so an inherited [Authorize] would make the example uncallable. Delete
/// this attribute with the rest of the sample — a real endpoint inherits the closed default.
/// </summary>
[Route("api/v1/[controller]")]
[AllowAnonymous]
public sealed class OrdersController : ApiController
{
    /// <summary>Places a new item.</summary>
    /// <param name="request">The item to place.</param>
    /// <param name="cancellationToken">Observed while the command runs.</param>
    /// <returns>The identifier of the new item, or the rendered error.</returns>
    [HttpPost]
    public async Task<ActionResult<PlaceOrderResponse>> Place(
        PlaceOrderRequest request,
        CancellationToken cancellationToken)
    {
        var lines = request.Lines?.Select(line => new OrderLine(line.ProductId, line.Quantity)).ToArray() ?? [];
        var result = await Sender.Send(new PlaceOrderCommand(request.Reference, lines), cancellationToken);

        return result.Match<ActionResult<PlaceOrderResponse>>(
            id => Created($"{Request.Path}/{id}", new PlaceOrderResponse(id)),
            errors => Problem(errors));
    }
}
