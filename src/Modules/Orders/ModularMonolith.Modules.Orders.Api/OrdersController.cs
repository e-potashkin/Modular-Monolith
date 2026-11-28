// SAMPLE: delete this file when you build your own module.
using Microsoft.AspNetCore.Mvc;
using ModularMonolith.Contracts.Orders.Requests;
using ModularMonolith.Contracts.Orders.Responses;
using ModularMonolith.Modules.Orders.Application;
using ModularMonolith.SharedKernel.Api.Controllers;

namespace ModularMonolith.Modules.Orders.Api;

/// <summary>
/// The example endpoint. It sits on the shared base controller, which requires an authenticated
/// caller and renders errors. The module opts out of neither and maps no status code of its own.
/// </summary>
[Route("api/v1/[controller]")]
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
        var result = await Sender.Send(new PlaceOrderCommand(request.Reference, request.PlacedOn), cancellationToken);

        return result.Match<ActionResult<PlaceOrderResponse>>(
            id => Created($"{Request.Path}/{id}", new PlaceOrderResponse(id)),
            errors => Problem(errors));
    }
}
