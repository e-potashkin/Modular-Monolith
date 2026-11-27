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
    /// <summary>
    /// Finds every module in the given assemblies, registers its services, registers each module
    /// as a singleton <see cref="IModule"/>, and adds its controllers to the MVC pipeline as an
    /// application part.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="moduleAssemblies">The assemblies to search for modules.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <exception cref="InvalidOperationException">A module type cannot be instantiated.</exception>
    public static IServiceCollection AddModules(
        this IServiceCollection services,
        IConfiguration configuration,
        params Assembly[] moduleAssemblies)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(moduleAssemblies);

        var modules = moduleAssemblies
            .SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IModule).IsAssignableFrom(type))
            .Select(Instantiate)
            .OrderBy(module => module.Name, StringComparer.Ordinal)
            .ToList();

        var mvc = services.AddControllers();
        foreach (var module in modules)
        {
            module.RegisterServices(services, configuration);
            services.AddSingleton(module);
            mvc.AddApplicationPart(module.PresentationAssembly);
        }

        return services;
    }

    private static IModule Instantiate(Type moduleType)
    {
        try
        {
            return (IModule)Activator.CreateInstance(moduleType)!;
        }
        catch (Exception exception) when (exception is MissingMethodException or TargetInvocationException)
        {
            throw new InvalidOperationException(
                $"Module '{moduleType.FullName}' could not be instantiated. A module needs a public parameterless constructor.",
                exception);
        }
    }
}
