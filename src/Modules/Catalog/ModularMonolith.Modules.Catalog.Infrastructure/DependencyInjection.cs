using ModularMonolith.Modules.Catalog.Application.Persistence;
using ModularMonolith.Modules.Catalog.Domain.Entities;
using ModularMonolith.Modules.Catalog.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Application.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Migrations;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Catalog.Infrastructure;

/// <summary>Registers the Catalog module's infrastructure layer.</summary>
public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>Registers the module's context in its own schema and makes it a migration target.</summary>
        /// <param name="migrationOrder">The position of the module's migrations in the migration pass.</param>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddInfrastructure(int migrationOrder)
        {
            ArgumentNullException.ThrowIfNull(services);

            services.AddModuleDataAccess<CatalogDbContext>(CatalogDbContext.SchemaName);
            services.AddScoped<ICatalogUnitOfWork>(provider => provider.GetRequiredService<CatalogDbContext>());

            // The shared implementation, directly: this module's repository needs no method of
            // its own. A module that needs one derives from Repository<T> and registers that.
            services.AddScoped<IRepository<Product>>(provider =>
                new Repository<Product>(provider.GetRequiredService<CatalogDbContext>()));
            services.AddMigrationTarget<CatalogDbContext>("Catalog", migrationOrder);

            return services;
        }
    }
}
