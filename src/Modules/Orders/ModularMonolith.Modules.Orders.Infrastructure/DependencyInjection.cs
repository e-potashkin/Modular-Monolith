using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Application.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Migrations;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;

using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Order;

namespace ModularMonolith.Modules.Orders.Infrastructure;

/// <summary>Registers the Orders module's infrastructure layer.</summary>
public static class DependencyInjection
{
    /// <summary>Registers the module's context in its own schema and makes it a migration target.</summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="migrationOrder">The position of the module's migrations in the migration pass.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, int migrationOrder)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddModuleDataAccess<OrdersDbContext>(OrdersDbContext.SchemaName);
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<OrdersDbContext>());
        services.AddScoped<IRepository<Aggregate>, OrderRepository>();
        services.AddMigrationTarget<OrdersDbContext>("Orders", migrationOrder);

        return services;
    }
}
