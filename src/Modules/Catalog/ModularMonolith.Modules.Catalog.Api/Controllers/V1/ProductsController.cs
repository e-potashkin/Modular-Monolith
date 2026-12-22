using Microsoft.AspNetCore.Authorization;
using ModularMonolith.Contracts.Catalog.Requests;
using ModularMonolith.Contracts.Catalog.Responses;
using ModularMonolith.Modules.Catalog.Application.Commands.AddProduct;
using ModularMonolith.SharedKernel.Api.Controllers;

namespace ModularMonolith.Modules.Catalog.Api.Controllers.V1;

/// <summary>
/// The products endpoints. They sit on the shared base controller, which renders errors in one
/// place, and this controller maps no status code of its own.
///
/// Every endpoint is <see cref="AllowAnonymousAttribute"/> by a deliberate decision: this module
/// is an example, and an example nobody can call teaches nothing. The base controller's
/// [Authorize] is untouched, and a real endpoint inherits the closed default.
/// </summary>
[Route("api/v1/[controller]")]
[AllowAnonymous]
public sealed class ProductsController : ApiController
{
    /// <summary>Adds a product.</summary>
    /// <param name="request">The product to add.</param>
    /// <param name="cancellationToken">Observed while the command runs.</param>
    /// <returns>The identifier of the new product, or the rendered error.</returns>
    [HttpPost]
    public async Task<ActionResult<AddProductResponse>> Add(AddProductRequest request, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new AddProductCommand(request.Name, request.Price), cancellationToken);

        return result.Match<ActionResult<AddProductResponse>>(
            id => Created($"{Request.Path}/{id}", new AddProductResponse(id)),
            errors => Problem(errors));
    }
}
