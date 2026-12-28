using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Catalog.Application.Services;
using ModularMonolith.Modules.Catalog.Contracts;

namespace ModularMonolith.Modules.Catalog.Application;

/// <summary>Registers the Catalog module's application layer.</summary>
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

            // The contract another module asks. Scoped, because it reads through the request's context.
            services.AddScoped<IProductAvailabilityService, ProductAvailabilityService>();

            return services;
        }
    }
}
