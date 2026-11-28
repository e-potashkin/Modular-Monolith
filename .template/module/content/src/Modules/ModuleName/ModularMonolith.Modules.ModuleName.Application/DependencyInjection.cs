using Microsoft.Extensions.DependencyInjection;

namespace ModularMonolith.Modules.ModuleName.Application;

/// <summary>Registers the ModuleName module's application layer.</summary>
public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers the services this module's application layer owns. The mediator, its pipeline
        /// behaviours and the validators are not among them: the host registers those once, for
        /// every module assembly discovery found, and a module that registers them again relies on
        /// the container to discard the second registration.
        /// </summary>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddApplication()
        {
            ArgumentNullException.ThrowIfNull(services);

            return services;
        }
    }
}
