using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Application;

namespace ModularMonolith.Modules.ModuleName.Application;

/// <summary>Registers the ModuleName module's application layer.</summary>
public static class DependencyInjection
{
    /// <summary>Registers the mediator and the validators found in this assembly.</summary>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services.AddSharedApplication(typeof(DependencyInjection).Assembly);
    }
}
