// SAMPLE: delete this file when you build your own module.
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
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
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

    private static PlaceEntityNameRequest Valid => new("item-1");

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
            new PlaceEntityNameRequest(string.Empty));
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(problem!.Errors).IsNotEmpty();
        host.Repository.DidNotReceive().Add(Arg.Any<EntityName>());
    }

    /// <summary>The placement moment is the system's. The caller neither sends one nor changes it.</summary>
    /// <param name="json">The body of the request.</param>
    /// <returns>The running test.</returns>
    [Test]
    [Arguments("""{"name":"item-1"}""")]
    [Arguments("""{"name":"item-1","placedOn":"2020-01-01T10:00:00+02:00"}""")]
    public async Task The_stored_moment_is_the_systems_whatever_the_caller_sends(string json)
    {
        await using var host = await ModuleNameApiHost.StartAsync(
            withAuthenticationScheme: true,
            services => services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now)));
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        var response = await host.Client.PostAsync("api/v1/modulename", content);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        host.Repository.Received(1).Add(Arg.Is<EntityName>(stored => stored.PlacedOn == Now));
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

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
