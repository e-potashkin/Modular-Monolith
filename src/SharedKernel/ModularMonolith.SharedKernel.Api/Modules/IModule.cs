using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ModularMonolith.SharedKernel.Api.Modules;

/// <summary>
/// One module of the monolith. The host discovers modules and wires each one in; a module is the
/// only thing allowed to register its own services, and its controllers reach the pipeline as an
/// application part rather than by a global scan, so the boundary stays explicit.
/// A module type must have a public parameterless constructor; nothing enforces this at compile time.
/// </summary>
public interface IModule
{
    /// <summary>The module's name.</summary>
    string Name { get; }

    /// <summary>The module's database schema.</summary>
    string Schema { get; }

    /// <summary>The assembly holding the module's controllers.</summary>
    Assembly PresentationAssembly { get; }

    /// <summary>The position of the module's migrations in the migration pass. The platform schema uses 0.</summary>
    int MigrationOrder { get; }

    /// <summary>Registers the module's services.</summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="configuration">The application configuration.</param>
    void RegisterServices(IServiceCollection services, IConfiguration configuration);
}
