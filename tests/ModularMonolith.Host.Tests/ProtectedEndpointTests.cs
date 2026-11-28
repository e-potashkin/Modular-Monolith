using System.Net;
using Microsoft.AspNetCore.Mvc;
using ModularMonolith.SharedKernel.Api.Controllers;

namespace ModularMonolith.Host.Tests;

/// <summary>
/// A controller on the shared base, so it inherits [Authorize] the way a real module endpoint
/// does. It exists to prove what an unauthenticated caller is answered.
/// </summary>
[Route("api/test/protected")]
public sealed class ProtectedTestController : ApiController
{
    /// <summary>Never reached by an anonymous caller.</summary>
    /// <returns>No content, when the caller is authenticated.</returns>
    [HttpGet]
    public IActionResult Get() => NoContent();
}

/// <summary>What an unauthenticated caller gets from an endpoint that requires an identity.</summary>
public sealed class ProtectedEndpointTests
{
    [Test]
    public async Task Unauthenticated_request_is_denied_with_401_not_a_server_error()
    {
        // The skeleton chooses no authentication scheme. Before the placeholder scheme existed
        // this threw, because [Authorize] had nothing to challenge with, and the caller saw a 500.
        await using var factory = new SmokeTestFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/test/protected", UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }
}
