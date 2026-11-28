using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Application.Behaviors;

namespace ModularMonolith.SharedKernel.Application;

/// <summary>Registers the application-layer services every module shares.</summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the mediator, its pipeline behaviours and the validators found in the given
    /// assemblies. Each module passes its own application assembly.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="moduleAssemblies">The module application assemblies to scan.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddSharedApplication(
        this IServiceCollection services,
        params Assembly[] moduleAssemblies)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(moduleAssemblies);

        var assemblies = moduleAssemblies.Length == 0
            ? [typeof(DependencyInjection).Assembly]
            : moduleAssemblies;

        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssemblies(assemblies);

            // Order matters: logging wraps validation, so a request rejected by validation
            // is still logged as handled, with its errors.
            configuration.AddOpenBehavior(typeof(LoggingBehavior<,>));
            configuration.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddValidatorsFromAssemblies(assemblies, includeInternalTypes: true);

        return services;
    }
}
