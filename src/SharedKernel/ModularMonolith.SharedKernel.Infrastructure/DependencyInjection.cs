using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Application.Tenancy;
using ModularMonolith.SharedKernel.Infrastructure.Migrations;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Persistence.Admin;
using ModularMonolith.SharedKernel.Infrastructure.Persistence.Core;
using ModularMonolith.SharedKernel.Infrastructure.Tenancy;

namespace ModularMonolith.SharedKernel.Infrastructure;

/// <summary>Registers the infrastructure every module shares.</summary>
public static class DependencyInjection
{
    /// <summary>The configuration key holding the admin database connection string.</summary>
    public const string AdminConnectionName = "Admin";

    /// <summary>
    /// Registers the tenant context, the tenant registry, the core schema and the migration
    /// runner. The tenant context is scoped on purpose: connection settings vary per tenant, and
    /// a cached singleton would serve one tenant's data to another.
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

        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());

        var adminConnection = configuration.GetConnectionString(AdminConnectionName)
                              ?? configuration.GetConnectionString("Postgres")
                              ?? throw new InvalidOperationException(
                                  $"No '{AdminConnectionName}' or 'Postgres' connection string is configured.");

        services.AddDbContext<AdminDbContext>(options =>
            options.UseNpgsql(adminConnection, npgsql =>
                npgsql.MigrationsHistoryTable(
                    HistoryRepository.DefaultTableName,
                    AdminDbContext.Schema)));

        services.AddScoped<ITenantRegistry, TenantRegistry>();
        services.AddScoped<ConfiguredTenantSeeder>();

        // The core schema lives inside every tenant database and is migrated before any module.
        services.AddSingleton<ITenantDbContextFactory<CoreDbContext>>(
            new TenantDbContextFactory<CoreDbContext>(Schemas.Core));
        services.AddMigrationTarget<CoreDbContext>(Schemas.Core, order: 0);

        services.AddSingleton<MigrationRunner>();

        return services;
    }
}
