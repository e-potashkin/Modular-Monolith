using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.Host.Tests;

/// <summary>AC-10 at host level: the guard refuses a host with no module, and the real host finds its module.</summary>
public sealed class ModuleRequirementTests
{
    [Test]
    public async Task The_guard_refuses_to_serve_when_no_module_is_registered_and_names_what_was_searched()
    {
        // The real host now references the Orders module, so the refusal is proven on the guard itself.
        await using var provider = new ServiceCollection().BuildServiceProvider();

        var exception = await Assert.That(() => ModuleRegistry.EnsureAnyModuleRegistered(provider))
            .Throws<InvalidOperationException>();

        await Assert.That(exception!.Message).Contains("*.Modules.*");
        await Assert.That(exception!.Message).Contains("found");
    }

    [Test]
    public async Task The_real_host_discovers_the_generated_Orders_module_and_does_not_refuse()
    {
        await using var factory = new WebApplicationFactory<Program>();

        var modules = factory.Services.GetServices<IModule>().Select(module => module.Name).ToList();

        await Assert.That(modules).Contains("Orders");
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
