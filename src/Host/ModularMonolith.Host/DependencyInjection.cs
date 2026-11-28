using System.Reflection;
using Microsoft.AspNetCore.Authentication;
using ModularMonolith.SharedKernel.Api.Authentication;
using ModularMonolith.SharedKernel.Api.HealthChecks;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Infrastructure;
using ModularMonolith.SharedKernel.Infrastructure.HealthChecks;

namespace ModularMonolith.Host;

/// <summary>Everything the host registers, so <c>Program</c> stays a composition root.</summary>
internal static class DependencyInjection
{
    /// <summary>Registers the shared kernel, the discovered modules and the host's own services.</summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="moduleAssemblies">The module assemblies discovery found.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddHostServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IReadOnlyCollection<Assembly> moduleAssemblies)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(moduleAssemblies);

        return services
            .AddSharedApplication([.. moduleAssemblies])
            .AddSharedInfrastructure(configuration)
            .AddModules(configuration, [.. moduleAssemblies])
            .AddInfrastructureHealthChecks(configuration)
            .AddStartedHealthCheck()
            .AddPlaceholderAuthentication()
            .AddAuthorization();
    }

    /// <summary>
    /// Adds the check that keeps readiness failing while the host is still starting, so an
    /// instance does not join the load balancer before it can serve.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The same service collection, for chaining.</returns>
    private static IServiceCollection AddStartedHealthCheck(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddCheck<ApplicationStartedHealthCheck>("started", tags: [InfrastructureHealthChecks.ReadyTag]);

        return services;
    }

    /// <summary>
    /// Registers a scheme that authenticates nobody.
    /// </summary>
    /// <remarks>
    /// The skeleton chooses no authentication scheme, and with none registered at all
    /// <c>[Authorize]</c> has nothing to challenge with and throws, so an anonymous caller sees a
    /// 500. This placeholder makes that a 401. A deployment replaces it with its own.
    /// </remarks>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The same service collection, for chaining.</returns>
    private static IServiceCollection AddPlaceholderAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(NoSchemeAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, NoSchemeAuthenticationHandler>(
                NoSchemeAuthenticationHandler.SchemeName,
                configureOptions: null);

        return services;
    }
}
