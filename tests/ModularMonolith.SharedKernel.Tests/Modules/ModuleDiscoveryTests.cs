using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyModel;
using ModularMonolith.SharedKernel.Api.Modules;

namespace ModularMonolith.SharedKernel.Tests.Modules;

/// <summary>
/// Module discovery reads the dependency manifest (the DependencyContext), not the reference list or
/// the loaded assemblies, so a module project that is referenced but never used is still found.
/// </summary>
public sealed class ModuleDiscoveryTests
{
    private static RuntimeLibrary Library(string name, string type) =>
        new(
            type,
            name,
            "1.0.0",
            hash: string.Empty,
            runtimeAssemblyGroups: [],
            nativeLibraryGroups: [],
            resourceAssemblies: [],
            dependencies: [],
            serviceable: false);

    private static DependencyContext Context(params RuntimeLibrary[] libraries) =>
        new(
            new TargetInfo(".NETCoreApp,Version=v11.0", runtime: null, runtimeSignature: null, isPortable: true),
            CompilationOptions.Default,
            compileLibraries: [],
            runtimeLibraries: libraries,
            runtimeGraph: []);

    // Stands in for the real loader; every requested assembly resolves to this test assembly.
    private static Assembly LoadFixture(AssemblyName _) => typeof(ModuleDiscoveryTests).Assembly;

    [Test]
    public async Task A_referenced_but_unused_module_project_is_discovered()
    {
        // ADR-0002's probe: nothing references this module's types, so the reference list, the
        // loaded-assembly scan and the compiler all miss it. Only the dependency manifest lists it.
        var context = Context(
            Library("ModularMonolith.Modules.Orders", "project"),
            Library("ModularMonolith.SharedKernel.Api", "project"),
            Library("Microsoft.Extensions.Logging", "package"));
        var requested = new List<string>();

        var assemblies = ModuleDiscovery.DiscoverAssemblies(context, name =>
        {
            requested.Add(name.Name!);
            return LoadFixture(name);
        });

        await Assert.That(requested).IsEquivalentTo(["ModularMonolith.Modules.Orders"]);
        await Assert.That(assemblies.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_module_library_holding_no_IModule_contributes_nothing_and_is_not_an_error()
    {
        var context = Context(Library("ModularMonolith.Modules.Empty", "project"));
        var emptyAssembly = typeof(string).Assembly; // exports no IModule

        var assemblies = ModuleDiscovery.DiscoverAssemblies(context, _ => emptyAssembly);
        var services = new ServiceCollection();
        services.AddModules(new ConfigurationBuilder().Build(), [.. assemblies]);

        await Assert.That(services.Any(d => d.ServiceType == typeof(IModule))).IsFalse();
    }

    [Test]
    public async Task A_library_whose_assembly_cannot_be_loaded_throws_naming_the_assembly()
    {
        var context = Context(Library("ModularMonolith.Modules.Broken", "project"));

        Exception? thrown = null;
        try
        {
            ModuleDiscovery.DiscoverAssemblies(context, _ => throw new FileNotFoundException("missing"));
        }
        catch (Exception exception)
        {
            thrown = exception;
        }

        await Assert.That(thrown).IsNotNull();
        await Assert.That(thrown!.Message).Contains("ModularMonolith.Modules.Broken");
    }

    [Test]
    public async Task A_package_library_named_like_a_module_is_not_discovered()
    {
        var context = Context(Library("Acme.Modules.Billing", "package"));
        var loaded = false;

        var assemblies = ModuleDiscovery.DiscoverAssemblies(context, name =>
        {
            loaded = true;
            return LoadFixture(name);
        });

        await Assert.That(assemblies).IsEmpty();
        await Assert.That(loaded).IsFalse();
    }
}
