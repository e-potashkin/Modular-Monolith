// SAMPLE: delete this file when you build your own module.
using Microsoft.AspNetCore.Mvc;
using ModularMonolith.Contracts.ModuleName.Requests;
using ModularMonolith.Contracts.ModuleName.Responses;
using ModularMonolith.Modules.ModuleName.Application;
using ModularMonolith.SharedKernel.Api.Controllers;

namespace ModularMonolith.Modules.ModuleName.Api;

/// <summary>
/// The example endpoint. It sits on the shared base controller, which requires an authenticated
/// caller and renders errors. The module opts out of neither and maps no status code of its own.
/// </summary>
[Route("api/v1/[controller]")]
public sealed class ModuleNameController : ApiController
{
    /// <summary>Places a new item.</summary>
    /// <param name="request">The item to place.</param>
    /// <param name="cancellationToken">Observed while the command runs.</param>
    /// <returns>The identifier of the new item, or the rendered error.</returns>
    [HttpPost]
    public async Task<ActionResult<PlaceEntityNameResponse>> Place(
        PlaceEntityNameRequest request,
        CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new PlaceEntityNameCommand(request.Reference, request.PlacedOn), cancellationToken);

        return result.Match<ActionResult<PlaceEntityNameResponse>>(
            id => Created($"{Request.Path}/{id}", new PlaceEntityNameResponse(id)),
            errors => Problem(errors));
    }
}
