using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Application.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Migrations;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

namespace ModularMonolith.Modules.Orders.Infrastructure;

/// <summary>Registers the Orders module's infrastructure layer.</summary>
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

            services.AddModuleDataAccess<OrdersDbContext>(OrdersDbContext.SchemaName);
            services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<OrdersDbContext>());

            // The shared implementation, directly: this module's repository added no method of
            // its own. A module that needs one derives from Repository<T> and registers that.
            services.AddScoped<IRepository<Aggregate>>(provider =>
                new Repository<Aggregate>(provider.GetRequiredService<OrdersDbContext>()));
            services.AddMigrationTarget<OrdersDbContext>("Orders", migrationOrder);

            return services;
        }
    }
}
