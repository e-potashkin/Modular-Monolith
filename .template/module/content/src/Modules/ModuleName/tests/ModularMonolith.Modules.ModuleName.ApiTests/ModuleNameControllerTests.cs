// SAMPLE: delete this file when you build your own module.
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModularMonolith.Contracts.ModuleName.Requests;
using ModularMonolith.Contracts.ModuleName.Responses;
using ModularMonolith.Modules.ModuleName.Api.Controllers.V1;
using ModularMonolith.Modules.ModuleName.Domain.Entities;
using ModularMonolith.SharedKernel.Api.Controllers;
using NSubstitute;

namespace ModularMonolith.Modules.ModuleName.ApiTests;

/// <summary>
/// The example operation, called over HTTP. AC-12: it answers in a deployment that supplies no
/// authentication scheme, because the sample opts out. AC-02: it answers to an authenticated
/// caller. The base controller renders a validation failure in one place.
/// </summary>
public sealed class ModuleNameControllerTests
{
    private static PlaceEntityNameRequest Valid => new("item-1", DateTimeOffset.UtcNow);

    [Test]
    public async Task The_operation_answers_when_no_authentication_scheme_is_configured()
    {
        // The skeleton supplies no scheme. Without the sample's [AllowAnonymous] the inherited
        // [Authorize] has nothing to challenge with, so the request answers 500.
        await using var host = await ModuleNameApiHost.StartAsync(withAuthenticationScheme: false);

        var response = await host.Client.PostAsJsonAsync("api/v1/modulename", Valid);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task The_operation_answers_an_authenticated_caller_with_the_new_identifier()
    {
        await using var host = await ModuleNameApiHost.StartAsync(withAuthenticationScheme: true);

        var response = await host.Client.PostAsJsonAsync("api/v1/modulename", Valid);
        var body = await response.Content.ReadFromJsonAsync<PlaceEntityNameResponse>();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(body!.Id).IsNotEqualTo(Guid.Empty);
        host.Repository.Received(1).Add(Arg.Any<EntityName>());
    }

    [Test]
    public async Task A_request_that_fails_validation_is_rendered_as_a_validation_problem()
    {
        await using var host = await ModuleNameApiHost.StartAsync(withAuthenticationScheme: true);

        var response = await host.Client.PostAsJsonAsync(
            "api/v1/modulename",
            new PlaceEntityNameRequest(string.Empty, DateTimeOffset.UtcNow));
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(problem!.Errors).IsNotEmpty();
        host.Repository.DidNotReceive().Add(Arg.Any<EntityName>());
    }

    /// <summary>A missing moment must not be stored as the first day of year 1.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_request_without_the_moment_is_refused_and_names_the_field()
    {
        await using var host = await ModuleNameApiHost.StartAsync(withAuthenticationScheme: true);

        var response = await host.Client.PostAsJsonAsync("api/v1/modulename", new { name = "item-1" });
        var problem = await response.Content.ReadAsStringAsync();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(problem).Contains("placedOn");
        host.Repository.DidNotReceive().Add(Arg.Any<EntityName>());
    }

    [Test]
    public async Task Controller_is_built_on_the_shared_base_controller()
    {
        await Assert.That(typeof(ModuleNameController).BaseType).IsEqualTo(typeof(ApiController));
    }

    [Test]
    public async Task Base_controller_still_requires_an_authenticated_caller()
    {
        var onBase = typeof(ApiController).GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true);

        await Assert.That(onBase).IsNotEmpty();
    }
}
