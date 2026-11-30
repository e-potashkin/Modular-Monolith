using System.Net;
using Microsoft.AspNetCore.Mvc;
using ModularMonolith.SharedKernel.Api.Controllers;

namespace ModularMonolith.Modules.Orders.ApiTests;

/// <summary>
/// The posture `security.md` states, proven rather than reflected over: an endpoint on the shared
/// base controller requires an authenticated caller, and a deployment that supplies no
/// authentication scheme gets a service whose endpoints cannot be satisfied — the request raises
/// rather than returning 401, because `[Authorize]` has nothing to challenge with. That is the
/// safe direction to fail, and it is deliberate.
///
/// The Orders endpoints cannot show this: they opt out with [AllowAnonymous], which is why they
/// are callable, and AC-10 keeps it that way — an example nobody can call teaches nothing. This
/// controller does not opt out, so it stands for every endpoint a module author writes.
/// </summary>
public sealed class ClosedByDefaultTests
{
    [Test]
    public async Task An_endpoint_that_does_not_opt_out_raises_when_no_scheme_is_configured()
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: false);

        // It raises rather than answering 401, and that is deliberate: a 401 would read as a
        // rejected token, where the truth is that the deployment configured no scheme at all.
        var exception = await Assert.That(async () => await host.Client.GetAsync("api/v1/closed"))
            .Throws<InvalidOperationException>();

        await Assert.That(exception!.Message).Contains("DefaultChallengeScheme");
    }

    [Test]
    public async Task An_endpoint_that_does_not_opt_out_answers_once_a_scheme_is_supplied()
    {
        await using var host = await OrdersApiHost.StartAsync(withAuthenticationScheme: true);

        var response = await host.Client.GetAsync("api/v1/closed");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }
}

/// <summary>
/// An endpoint that inherits the closed default, standing in for one a module author writes. It
/// carries no <see cref="Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute"/>.
/// </summary>
[Route("api/v1/closed")]
public sealed class ClosedController : ApiController
{
    /// <summary>Answers an authenticated caller.</summary>
    /// <returns>An empty success.</returns>
    [HttpGet]
    public IActionResult Get() => Ok();
}
