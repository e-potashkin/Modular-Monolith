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

        services.AddSingleton(new SearchedAssemblies([.. moduleAssemblies.Select(assembly => assembly.GetName().Name ?? assembly.FullName ?? "unknown")]));

        var mvc = services.AddControllers();
        foreach (var module in modules)
        {
            module.RegisterServices(services, configuration);
            services.AddSingleton(module);
            mvc.AddApplicationPart(module.PresentationAssembly);
        }

        return services;
    }

    /// <summary>Tells whether the start arguments ask for the migration pass (<c>migrate</c>, any casing).</summary>
    /// <param name="args">The command-line arguments of the host.</param>
    /// <returns><see langword="true"/> when any argument is <c>migrate</c>.</returns>
    public static bool IsMigrationPass(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return args.Contains("migrate", StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Refuses to serve when no module is registered. A host without a module answers health checks
    /// and nothing else, which looks healthy while doing no work. See ADR-0005.
    /// </summary>
    /// <param name="provider">The built service provider.</param>
    /// <exception cref="InvalidOperationException">No <see cref="IModule"/> is registered.</exception>
    public static void EnsureAnyModuleRegistered(IServiceProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        if (provider.GetServices<IModule>().Any())
        {
            return;
        }

        var searched = provider.GetService<SearchedAssemblies>()?.Names ?? [];
        var found = searched.Count == 0 ? "none" : string.Join(", ", searched);
        throw new InvalidOperationException(
            "No module found, so the host refuses to serve. Discovery searched the dependency manifest for "
            + $"project libraries named '*.Modules.*' and found these assemblies: {found}. "
            + "Add a module project (see the module generator) and reference it from the host.");
    }

    private sealed record SearchedAssemblies(IReadOnlyList<string> Names);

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
