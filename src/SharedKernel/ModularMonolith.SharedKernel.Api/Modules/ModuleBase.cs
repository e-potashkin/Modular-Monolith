using System.Globalization;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ModularMonolith.SharedKernel.Api.Modules;

/// <summary>
/// Supplies the defaults of <see cref="IModule"/>, so a module declares only what differs.
/// A module type must have a public parameterless constructor.
/// </summary>
public abstract class ModuleBase : IModule
{
    /// <summary>The migration order every module shares by default. The platform schema uses 0.</summary>
    public const int DefaultMigrationOrder = 100;

    private const string TypeSuffix = "Module";

    /// <summary>
    /// The name from the <see cref="ModuleAttribute"/> on the concrete type. Without the attribute,
    /// the type name with a trailing "Module" removed.
    /// </summary>
    public virtual string Name => GetType().GetCustomAttribute<ModuleAttribute>()?.Name ?? NameFromType(GetType());

    /// <summary>The name lower-cased (invariant culture), matching the platform schema's spelling.</summary>
    public virtual string Schema => Name.ToLower(CultureInfo.InvariantCulture);

    /// <summary>The assembly of the concrete module type.</summary>
    public virtual Assembly PresentationAssembly => GetType().Assembly;

    /// <summary>The shared <see cref="DefaultMigrationOrder"/>.</summary>
    public virtual int MigrationOrder => DefaultMigrationOrder;

    /// <summary>Registers the module's services. The default registers nothing.</summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="configuration">The application configuration.</param>
    public virtual void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    private static string NameFromType(Type type) =>
        type.Name.Length > TypeSuffix.Length && type.Name.EndsWith(TypeSuffix, StringComparison.Ordinal)
            ? type.Name[..^TypeSuffix.Length]
            : type.Name;
}
