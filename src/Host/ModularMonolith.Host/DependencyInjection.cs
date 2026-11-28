using System.Reflection;
using ModularMonolith.SharedKernel.Api.HealthChecks;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Infrastructure;
using ModularMonolith.SharedKernel.Infrastructure.HealthChecks;

namespace ModularMonolith.Host;

/// <summary>Everything the host registers, so <c>Program</c> stays a composition root.</summary>
internal static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>Registers the shared kernel, the discovered modules and the host's own services.</summary>
        /// <param name="configuration">The application configuration.</param>
        /// <param name="moduleAssemblies">The module assemblies discovery found.</param>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddHostServices(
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
                .AddAuthentication()
                .AddAuthorization();
        }

        /// <summary>
        /// Adds the check that keeps readiness failing while the host is still starting, so an
        /// instance does not join the load balancer before it can serve.
        /// </summary>
        /// <returns>The same service collection, for chaining.</returns>
        private IServiceCollection AddStartedHealthCheck()
        {
            services
                .AddHealthChecks()
                .AddCheck<ApplicationStartedHealthCheck>("started", tags: [InfrastructureHealthChecks.ReadyTag]);

            return services;
        }
    }
}
