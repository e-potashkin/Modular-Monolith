using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ModularMonolith.SharedKernel.Api.Modules;

/// <summary>
/// Discovers the modules present in the given assemblies and wires them into the host. Discovery
/// is explicit: the host passes the assemblies, so nothing registers itself by accident.
/// </summary>
public static class ModuleRegistry
{
    private static readonly List<ModuleDescriptor> Registered = [];

    /// <summary>The modules registered so far, ordered by name.</summary>
    public static IReadOnlyList<ModuleDescriptor> Modules => Registered;

    /// <summary>
    /// Finds every module in the given assemblies, registers its services, and adds its
    /// controllers to the MVC pipeline as an application part.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="moduleAssemblies">The assemblies to search for modules.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddModules(
        this IServiceCollection services,
        IConfiguration configuration,
        params Assembly[] moduleAssemblies)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(moduleAssemblies);

        Registered.Clear();

        var discovered = moduleAssemblies
            .SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .Where(type => type.GetInterfaces().Contains(typeof(IModule)))
            .Select(ModuleDescriptor.From)
            .OrderBy(module => module.Name, StringComparer.Ordinal)
            .ToList();

        foreach (var module in discovered)
        {
            module.Register(services, configuration);
            Registered.Add(module);
        }

        var mvc = services.AddControllers();
        foreach (var module in discovered)
        {
            mvc.AddApplicationPart(module.PresentationAssembly);
        }

        return services;
    }
}
