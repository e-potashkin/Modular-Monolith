// SAMPLE: delete this file when you build your own module.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModularMonolith.Contracts.ModuleName.Requests;
using ModularMonolith.Contracts.ModuleName.Responses;
using ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;
using ModularMonolith.SharedKernel.Api.Controllers;

namespace ModularMonolith.Modules.ModuleName.Api.Controllers.V1;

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
