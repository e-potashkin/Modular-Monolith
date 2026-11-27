using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.Host.Tests;

/// <summary>AC-10 at host level: serving with no module refuses to start.</summary>
public sealed class ModuleRequirementTests
{
    [Test]
    public async Task Serving_with_no_module_refuses_to_start_and_names_what_was_searched()
    {
        // This test assembly references no *.Modules.* project, so discovery finds nothing.
        await using var factory = new WebApplicationFactory<Program>();

        var exception = await Assert.That(() => factory.Services).Throws<InvalidOperationException>();

        await Assert.That(exception!.Message).Contains("*.Modules.*");
        await Assert.That(exception!.Message).Contains("found");
    }

    [Test]
    public async Task Serving_with_a_module_of_its_own_starts()
    {
        await using var factory = new SmokeTestFactory();

        var modules = factory.Services.GetServices<IModule>().Select(module => module.Name).ToList();

        await Assert.That(modules).Contains("SmokeTest");
    }
}

/// <summary>The trivial module the skeleton's tests register so the host boots on the serving path.</summary>
internal sealed class SmokeTestModule : ModuleBase;
