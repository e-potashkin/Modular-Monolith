using System.Reflection;
using ModularMonolith.SharedKernel.Api;
using ModularMonolith.SharedKernel.Api.ErrorHandling;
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
                .AddUnhandledExceptionHandler()
                .AddHostAuthentication()
                .AddAuthorization()
                .AddSwagger(title: "Modular Monolith API", description: "The HTTP API of every module this host serves.");
        }

        /// <summary>
        /// Adds the authentication services, with no scheme.
        /// </summary>
        /// <remarks>
        /// The skeleton chooses no authentication scheme: that is a decision of the service built
        /// from it, and the host only leaves the pipeline position for one. Until a deployment
        /// adds a scheme, an endpoint requiring an identity fails loudly, because
        /// <c>[Authorize]</c> has nothing to challenge with. The caller gets the fixed 500 answer
        /// and the logged exception names what is missing, where a 401 from a placeholder scheme
        /// would read as a rejected token.
        /// </remarks>
        /// <returns>The same service collection, for chaining.</returns>
        private IServiceCollection AddHostAuthentication()
        {
            services.AddAuthentication();

            return services;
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
