using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Application.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Migrations;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;

using Aggregate = global::ModularMonolith.Modules.ModuleName.Domain.EntityName;

namespace ModularMonolith.Modules.ModuleName.Infrastructure;

/// <summary>Registers the ModuleName module's infrastructure layer.</summary>
public static class DependencyInjection
{
    /// <summary>Registers the module's context in its own schema and makes it a migration target.</summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="migrationOrder">The position of the module's migrations in the migration pass.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, int migrationOrder)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddModuleDataAccess<ModuleNameDbContext>(ModuleNameDbContext.SchemaName);
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<ModuleNameDbContext>());
        services.AddScoped<IRepository<Aggregate>, EntityNameRepository>();
        services.AddMigrationTarget<ModuleNameDbContext>("ModuleName", migrationOrder);

        return services;
    }
}
