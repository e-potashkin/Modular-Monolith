using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ModularMonolith.SharedKernel.Api.Modules;

/// <summary>
/// One module of the monolith. The host discovers modules and wires each one in; a module is the
/// only thing allowed to register its own services, and its controllers reach the pipeline as an
/// application part rather than by a global scan, so the boundary stays explicit.
/// </summary>
public interface IModule
{
    /// <summary>The module's name, also used as its database schema.</summary>
    static abstract string Name { get; }

    /// <summary>The assembly holding the module's controllers.</summary>
    static abstract Assembly PresentationAssembly { get; }

    /// <summary>Registers the module's services.</summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="configuration">The application configuration.</param>
    static abstract void Register(IServiceCollection services, IConfiguration configuration);
}
