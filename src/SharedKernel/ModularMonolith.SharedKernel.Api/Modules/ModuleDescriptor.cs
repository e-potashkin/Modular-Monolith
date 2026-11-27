using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ModularMonolith.SharedKernel.Api.Modules;

/// <summary>A discovered module, reduced to what the host needs from it.</summary>
/// <param name="Name">The module's name, also its database schema.</param>
/// <param name="PresentationAssembly">The assembly holding the module's controllers.</param>
/// <param name="Register">Registers the module's services.</param>
public sealed record ModuleDescriptor(
    string Name,
    Assembly PresentationAssembly,
    Action<IServiceCollection, IConfiguration> Register)
{
    /// <summary>Builds a descriptor from a type implementing <see cref="IModule"/>.</summary>
    /// <param name="moduleType">The module type.</param>
    /// <returns>The descriptor.</returns>
    /// <exception cref="InvalidOperationException">The type does not expose the required members.</exception>
    public static ModuleDescriptor From(Type moduleType)
    {
        ArgumentNullException.ThrowIfNull(moduleType);

        const BindingFlags Flags = BindingFlags.Public | BindingFlags.Static;

        var name = moduleType.GetProperty(nameof(IModule.Name), Flags)?.GetValue(null) as string
                   ?? throw Missing(moduleType, nameof(IModule.Name));
        var presentation = moduleType.GetProperty(nameof(IModule.PresentationAssembly), Flags)
                               ?.GetValue(null) as Assembly
                           ?? throw Missing(moduleType, nameof(IModule.PresentationAssembly));
        var register = moduleType.GetMethod(nameof(IModule.Register), Flags)
                       ?? throw Missing(moduleType, nameof(IModule.Register));

        return new ModuleDescriptor(
            name,
            presentation,
            (services, configuration) => register.Invoke(null, [services, configuration]));
    }

    private static InvalidOperationException Missing(Type moduleType, string member) =>
        new($"Module '{moduleType.FullName}' does not expose the static member '{member}'.");
}
