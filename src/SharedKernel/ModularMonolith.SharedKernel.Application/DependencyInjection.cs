using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModularMonolith.SharedKernel.Application.Behaviors;
using ModularMonolith.SharedKernel.Application.Configuration;

namespace ModularMonolith.SharedKernel.Application;

/// <summary>Registers the application-layer services every module shares.</summary>
public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers the mediator, its pipeline behaviours and the validators found in the given
        /// assemblies. Each module passes its own application assembly.
        /// </summary>
        /// <param name="moduleAssemblies">The module application assemblies to scan.</param>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddSharedApplication(params Assembly[] moduleAssemblies)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(moduleAssemblies);

            var assemblies = moduleAssemblies.Length == 0
                ? [typeof(DependencyInjection).Assembly]
                : moduleAssemblies;

            services.AddMediatR(configuration =>
            {
                configuration.RegisterServicesFromAssemblies(assemblies);

                // Order matters. Logging is outermost, so a request rejected further in is still
                // logged as handled with its errors. The feature gate comes before validation:
                // a request for a feature that is off should not report the shape of its input.
                configuration.AddOpenBehavior(typeof(LoggingBehavior<,>));
                configuration.AddOpenBehavior(typeof(FeatureFlagBehavior<,>));
                configuration.AddOpenBehavior(typeof(ValidationBehavior<,>));
            });

            services.AddValidatorsFromAssemblies(assemblies, includeInternalTypes: true);

            // Flags come from configuration unless a deployment registers its own source first.
            services.TryAddSingleton<IFeatureFlags, ConfigurationFeatureFlags>();

            // The system clock unless a deployment or a test registers its own first.
            services.TryAddSingleton(TimeProvider.System);

            return services;
        }
    }
}
