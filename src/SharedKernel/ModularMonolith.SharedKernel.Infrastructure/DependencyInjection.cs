using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Infrastructure.Migrations;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Persistence.Core;

namespace ModularMonolith.SharedKernel.Infrastructure;

/// <summary>Registers the infrastructure every module shares.</summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the core schema and the migration runner. A module declares its own persistence
    /// the same way, in two lines: <c>AddModuleDataAccess&lt;TContext&gt;(schema)</c> and
    /// <c>AddMigrationTarget&lt;TContext&gt;(name, order)</c>.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddSharedInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        // The core schema lives in the same database and is migrated before any module.
        services.AddModuleDataAccess<CoreDbContext>(Schemas.Core);
        services.AddMigrationTarget<CoreDbContext>(Schemas.Core, order: 0);

        services.AddSingleton<MigrationRunner>();

        return services;
    }
}
