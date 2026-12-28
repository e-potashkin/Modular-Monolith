using Microsoft.AspNetCore.Authorization;
using ModularMonolith.Contracts.Catalog.Requests;
using ModularMonolith.Contracts.Catalog.Responses;
using ModularMonolith.Modules.Catalog.Application.Commands.AddProduct;
using ModularMonolith.Modules.Catalog.Application.Commands.DeleteProduct;
using ModularMonolith.Modules.Catalog.Application.Commands.DiscontinueProduct;
using ModularMonolith.Modules.Catalog.Application.Common;
using ModularMonolith.Modules.Catalog.Application.Queries.GetProduct;
using ModularMonolith.Modules.Catalog.Application.Queries.ListProducts;
using ModularMonolith.Modules.Catalog.Domain.Entities;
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

    /// <summary>Discontinues a product. Another module's reaction runs outside this request.</summary>
    /// <param name="id">The product's identifier.</param>
    /// <param name="cancellationToken">Observed while the command runs.</param>
    /// <returns>No content, or the rendered error.</returns>
    [HttpPost("{id:guid}/discontinue")]
    public async Task<ActionResult> Discontinue(Guid id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new DiscontinueProductCommand(id), cancellationToken);

        return result.Match<ActionResult>(_ => NoContent(), errors => Problem(errors));
    }

    /// <summary>Deletes a product. Another module's reaction runs outside this request.</summary>
    /// <param name="id">The product's identifier.</param>
    /// <param name="cancellationToken">Observed while the command runs.</param>
    /// <returns>No content, or the rendered error.</returns>
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new DeleteProductCommand(id), cancellationToken);

        return result.Match<ActionResult>(_ => NoContent(), errors => Problem(errors));
    }

    /// <summary>Reads one product.</summary>
    /// <param name="id">The product's identifier.</param>
    /// <param name="cancellationToken">Observed while the query runs.</param>
    /// <returns>The product, or the rendered error.</returns>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProductResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new GetProductQuery(id), cancellationToken);

        return result.Match<ActionResult<ProductResponse>>(
            product => Ok(ToResponse(product)),
            errors => Problem(errors));
    }

    /// <summary>Reads one page of products, ordered by name and then by identifier.</summary>
    /// <param name="page">The page number. The first page is 1.</param>
    /// <param name="pageSize">How many products a page holds: 1 to 100.</param>
    /// <param name="cancellationToken">Observed while the query runs.</param>
    /// <returns>The page and the total number of products, or the rendered error.</returns>
    [HttpGet]
    public async Task<ActionResult<ProductPageResponse>> List(
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20)
    {
        var result = await Sender.Send(new ListProductsQuery(page, pageSize), cancellationToken);

        return result.Match<ActionResult<ProductPageResponse>>(
            products => Ok(new ProductPageResponse([.. products.Items.Select(ToResponse)], products.Total)),
            errors => Problem(errors));
    }

    private static ProductResponse ToResponse(ProductDetails product) =>
        new(product.Id, product.Name, product.Price, ToWire(product.Status));

    private static string ToWire(ProductStatus status) => status switch
    {
        ProductStatus.Active => "active",
        ProductStatus.Discontinued => "discontinued",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown product status."),
    };
}
