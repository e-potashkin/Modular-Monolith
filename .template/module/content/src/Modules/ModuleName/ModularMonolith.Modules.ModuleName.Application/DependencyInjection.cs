using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Application;

namespace ModularMonolith.Modules.ModuleName.Application;

/// <summary>Registers the ModuleName module's application layer.</summary>
public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>Registers the mediator and the validators found in this assembly.</summary>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddApplication()
        {
            ArgumentNullException.ThrowIfNull(services);

            return services.AddSharedApplication(typeof(DependencyInjection).Assembly);
        }
    }
}
