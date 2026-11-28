using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ModularMonolith.SharedKernel.Api.Modules;

/// <summary>
/// Wires the modules found in the given assemblies into the host. The host builds that list by
/// discovery: it reads its dependency manifest for project libraries named <c>*.Modules.*</c>. A
/// module is therefore found only when the host declares a dependency on it, so nothing registers
/// itself by accident and no list of modules is edited by hand.
/// </summary>
public static class ModuleRegistry
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Finds every module in the given assemblies, registers its services, registers each module
        /// as a singleton <see cref="IModule"/>, and adds its controllers to the MVC pipeline as an
        /// application part.
        /// </summary>
        /// <param name="configuration">The application configuration.</param>
        /// <param name="moduleAssemblies">The assemblies to search for modules.</param>
        /// <returns>The same service collection, for chaining.</returns>
        /// <exception cref="InvalidOperationException">A module type cannot be instantiated.</exception>
        public IServiceCollection AddModules(IConfiguration configuration, params Assembly[] moduleAssemblies)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(moduleAssemblies);

            var modules = moduleAssemblies
                .SelectMany(assembly => ExportedTypes(assembly))
                .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IModule).IsAssignableFrom(type))
                .Select(Instantiate)
                .OrderBy(module => module.Name, StringComparer.Ordinal)
                .ToList();

            EnsureNoCollisions(modules);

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

    /// <summary>
    /// Refuses two modules that claim one name, or one schema. A module owns its schema, and the
    /// schema is the name lower-cased, so two names differing only in capitalisation collide too.
    /// Both would add a migration target for the same schema.
    /// </summary>
    /// <param name="modules">The modules discovery found.</param>
    /// <exception cref="InvalidOperationException">Two modules share a name or a schema.</exception>
    public static void EnsureNoCollisions(IReadOnlyList<IModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);

        Refuse(modules, module => module.Name, "name", StringComparer.OrdinalIgnoreCase);
        Refuse(modules, module => module.Schema, "schema", StringComparer.Ordinal);
    }

    /// <summary>
    /// Reads an assembly's exported types, naming the assembly when they cannot be read — a module
    /// whose own transitive dependency is missing otherwise fails with no clue which one it was.
    /// </summary>
    /// <param name="assembly">The assembly to read.</param>
    /// <param name="reader">Reads the types. Defaults to <see cref="Assembly.GetExportedTypes"/>.</param>
    /// <returns>The assembly's exported types.</returns>
    /// <exception cref="InvalidOperationException">The assembly's types cannot be read.</exception>
    public static IEnumerable<Type> ExportedTypes(Assembly assembly, Func<Assembly, Type[]>? reader = null)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        reader ??= static candidate => candidate.GetExportedTypes();

        try
        {
            return reader(assembly);
        }
        catch (Exception exception) when (exception
            is ReflectionTypeLoadException
            or TypeLoadException
            or FileNotFoundException
            or FileLoadException
            or BadImageFormatException)
        {
            throw new InvalidOperationException(
                $"The types of module assembly '{assembly.GetName().Name}' could not be read. "
                + "A module assembly that is listed in the dependency manifest must be loadable with "
                + "every assembly it depends on.",
                exception);
        }
    }

    private static void Refuse(
        IReadOnlyList<IModule> modules,
        Func<IModule, string> selector,
        string what,
        StringComparer comparer)
    {
        var collision = modules
            .GroupBy(selector, comparer)
            .FirstOrDefault(group => group.Count() > 1);

        if (collision is null)
        {
            return;
        }

        // Each module's OWN spelling, not the group key: the key is whichever came first, so a
        // clash between "Orders" and "ORDERS" would name only one of them and the author would
        // search for a string that is not in the offending file.
        var claimants = string.Join(
            ", ",
            collision
                .Select(module => $"{module.GetType().Name} ('{selector(module)}')")
                .Order(StringComparer.Ordinal));

        throw new InvalidOperationException(
            $"More than one module claims the {what} '{collision.Key}': {claimants}. A module owns "
            + "its schema, and a module's schema is its name lower-cased, so two modules cannot "
            + "share either. Rename one of them.");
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
