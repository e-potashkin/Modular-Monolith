using System.Reflection;
using Microsoft.Extensions.DependencyModel;

namespace ModularMonolith.SharedKernel.Api.Modules;

/// <summary>
/// Finds module assemblies from the dependency manifest (the <see cref="DependencyContext"/>), so a
/// module project that is referenced but never used from code is still found. See ADR-0002.
/// </summary>
public static class ModuleDiscovery
{
    private const string ProjectType = "project";
    private const string ModuleNameMarker = ".Modules.";

    /// <summary>Discovers module assemblies from the application's own dependency manifest.</summary>
    /// <returns>The loaded assemblies of every project library named <c>*.Modules.*</c>.</returns>
    /// <exception cref="InvalidOperationException">The application has no dependency manifest.</exception>
    public static IReadOnlyList<Assembly> DiscoverAssemblies() =>
        DiscoverAssemblies(
            DependencyContext.Default
            ?? throw new InvalidOperationException(
                "Module discovery found no dependency manifest. DependencyContext.Default is null, so the "
                + "application's .deps.json file was not available to search for '*.Modules.*' project libraries."));

    /// <summary>Discovers module assemblies from the given dependency manifest.</summary>
    /// <param name="context">The dependency manifest to search.</param>
    /// <param name="loader">Loads an assembly by name. Defaults to <see cref="Assembly.Load(AssemblyName)"/>.</param>
    /// <returns>The loaded assemblies of every project library named <c>*.Modules.*</c>.</returns>
    /// <exception cref="InvalidOperationException">A matching library's assembly cannot be loaded.</exception>
    public static IReadOnlyList<Assembly> DiscoverAssemblies(
        DependencyContext context,
        Func<AssemblyName, Assembly>? loader = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        loader ??= Assembly.Load;

        return [
            .. context.RuntimeLibraries
                .Where(library => library.Type == ProjectType
                    && library.Name.Contains(ModuleNameMarker, StringComparison.Ordinal))
                .Select(library => Load(library.Name, loader))
        ];
    }

    private static Assembly Load(string name, Func<AssemblyName, Assembly> loader)
    {
        try
        {
            return loader(new AssemblyName(name));
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                $"Module assembly '{name}' is listed in the dependency manifest but could not be loaded.",
                exception);
        }
    }
}
