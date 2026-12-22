using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Infrastructure.Messaging;
using ModularMonolith.SharedKernel.Infrastructure.Migrations;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Persistence.Core;

namespace ModularMonolith.SharedKernel.Infrastructure;

/// <summary>Registers the infrastructure every module shares.</summary>
public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers the core schema, the migration runner and the event bus. A module declares its own persistence
        /// the same way, in two lines: <c>AddModuleDataAccess&lt;TContext&gt;(schema)</c> and
        /// <c>AddMigrationTarget&lt;TContext&gt;(name, order)</c>.
        /// </summary>
        /// <param name="configuration">The application configuration.</param>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddSharedInfrastructure(IConfiguration configuration)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configuration);

            // The core schema lives in the same database and is migrated before any module.
            services.AddModuleDataAccess<CoreDbContext>(Schemas.Core);
            services.AddMigrationTarget<CoreDbContext>(Schemas.Core, order: 0);

            services.AddSingleton<MigrationRunner>();

            return services.AddInMemoryEventBus();
        }

        /// <summary>
        /// Registers the in-memory event bus and the hosted reader that delivers its events. The
        /// handlers themselves are found by <c>AddSharedApplication</c>.
        /// </summary>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddInMemoryEventBus()
        {
            ArgumentNullException.ThrowIfNull(services);

            services.AddSingleton<InMemoryEventBus>();
            services.AddSingleton<IEventBus>(provider => provider.GetRequiredService<InMemoryEventBus>());
            services.AddHostedService<ModuleEventReader>();

            return services;
        }
    }
}
