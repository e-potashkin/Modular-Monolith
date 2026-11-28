using Microsoft.Extensions.DependencyInjection;

namespace ModularMonolith.Modules.ModuleName.Api;

/// <summary>Registers the ModuleName module's presentation layer.</summary>
public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>Registers what the module's controllers need. The module's controllers reach the pipeline as an application part.</summary>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddApi()
        {
            ArgumentNullException.ThrowIfNull(services);

            return services;
        }
    }
}
