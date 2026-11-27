using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ModularMonolith.Host.Tests;

/// <summary>
/// The skeleton's anchor test. It proves the host composes and serves: the dependency graph
/// resolves, the module registry runs with no modules, and the pipeline answers. Every later
/// feature test assumes this passes.
/// </summary>
public sealed class SkeletonSmokeTests
{
    [Test]
    public async Task Host_boots_and_answers_the_liveness_probe()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("Healthy");
    }

    [Test]
    public async Task Host_composes_its_service_graph()
    {
        await using var factory = new WebApplicationFactory<Program>();

        // Resolving the root provider forces every registration to be validated.
        var services = factory.Services;

        await Assert.That(services).IsNotNull();
    }
}
