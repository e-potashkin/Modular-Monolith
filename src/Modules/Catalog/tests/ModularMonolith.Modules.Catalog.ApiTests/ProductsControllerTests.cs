using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using ModularMonolith.Contracts.Catalog.Requests;
using ModularMonolith.Contracts.Catalog.Responses;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Domain.Events;
using NSubstitute;

namespace ModularMonolith.Modules.Catalog.ApiTests;

/// <summary>The products endpoints over HTTP, with persistence substituted.</summary>
public sealed class ProductsControllerTests
{
    /// <summary>AC-14: the module opts out of authentication, so both postures answer alike.</summary>
    /// <param name="withAuthenticationScheme">Whether a deployment supplied a scheme.</param>
    /// <returns>The running test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Adding_a_product_answers_201_with_its_identifier_and_location(bool withAuthenticationScheme)
    {
        await using var host = await CatalogApiHost.StartAsync(withAuthenticationScheme);
        Product? added = null;
        host.Repository.When(repository => repository.Add(Arg.Any<Product>())).Do(call => added = call.Arg<Product>());

        var response = await host.Client.PostAsJsonAsync("api/v1/products", new AddProductRequest("Product 0001", 19.99m));
        var body = await response.Content.ReadFromJsonAsync<AddProductResponse>();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(body!.Id).IsEqualTo(added!.Id);
        await Assert.That(response.Headers.Location!.ToString()).IsEqualTo($"/api/v1/products/{added.Id}");
        await Assert.That(added.DomainEvents.Single()).IsTypeOf<ProductAdded>();
        await host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task An_invalid_product_answers_400_naming_each_field_and_stores_nothing()
    {
        await using var host = await CatalogApiHost.StartAsync(withAuthenticationScheme: false);

        var response = await host.Client.PostAsJsonAsync("api/v1/products", new AddProductRequest(" ", -0.01m));
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(problem!.Errors.Keys).IsEquivalentTo(["Name", "Price"]);
        await Assert.That(problem.Errors["Name"]).IsEquivalentTo(["A product name is 1 to 200 characters."]);
        await Assert.That(problem.Errors["Price"]).IsEquivalentTo(["A price must not be negative."]);
        host.Repository.DidNotReceive().Add(Arg.Any<Product>());
    }

    /// <summary>A missing price must not become a product that costs nothing: no endpoint can change it later.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_missing_price_answers_400_naming_the_field_and_an_explicit_zero_is_accepted()
    {
        await using var host = await CatalogApiHost.StartAsync(withAuthenticationScheme: false);

        var missing = await host.Client.PostAsJsonAsync("api/v1/products", new { name = "Product 0001", Prise = 12.5m });
        var problem = await missing.Content.ReadAsStringAsync();

        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(problem).Contains("price");
        host.Repository.DidNotReceive().Add(Arg.Any<Product>());

        var free = await host.Client.PostAsJsonAsync("api/v1/products", new { name = "Product 0001", price = 0 });
        await Assert.That(free.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_missing_name_answers_400()
    {
        await using var host = await CatalogApiHost.StartAsync(withAuthenticationScheme: false);

        var response = await host.Client.PostAsJsonAsync("api/v1/products", new { price = 1 });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        host.Repository.DidNotReceive().Add(Arg.Any<Product>());
    }
}
