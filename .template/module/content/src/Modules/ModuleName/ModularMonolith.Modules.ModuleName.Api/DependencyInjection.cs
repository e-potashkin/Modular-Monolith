using Microsoft.Extensions.DependencyInjection;

namespace ModularMonolith.Modules.ModuleName.Api;

/// <summary>Registers the ModuleName module's presentation layer.</summary>
public static class DependencyInjection
{
    /// <summary>Registers what the module's controllers need. The module's controllers reach the pipeline as an application part.</summary>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddApi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services;
    }
}
