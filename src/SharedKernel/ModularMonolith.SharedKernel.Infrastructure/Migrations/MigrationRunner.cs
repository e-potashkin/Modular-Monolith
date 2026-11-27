using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Application.Tenancy;
using ModularMonolith.SharedKernel.Infrastructure.Persistence.Admin;
using ModularMonolith.SharedKernel.Infrastructure.Tenancy;

namespace ModularMonolith.SharedKernel.Infrastructure.Migrations;

/// <summary>
/// Applies every registered migration target to every enabled tenant database, in a fixed order:
/// the admin database first, then, per tenant, the core schema and then each module by its
/// declared order.
/// </summary>
/// <param name="services">The root service provider, used to open a scope per target.</param>
/// <param name="targets">Every registered target.</param>
/// <param name="logger">Records progress and failures.</param>
public sealed class MigrationRunner(
    IServiceProvider services,
    IEnumerable<MigrationTarget> targets,
    ILogger<MigrationRunner> logger)
{
    /// <summary>
    /// Runs the whole pass.
    /// </summary>
    /// <remarks>
    /// The failure policy is FAIL CLOSED: the first tenant that fails stops the run. Not
    /// migrating is recoverable because the next deployment retries it, whereas a half-migrated
    /// estate is discovered tenant by tenant, in production. Whether this is the right policy is
    /// still an open decision — see docs/roadmap.md, decision D1.
    /// </remarks>
    /// <param name="cancellationToken">Observed between targets.</param>
    /// <returns>The number of tenant databases migrated.</returns>
    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        await MigrateAdminAsync(cancellationToken).ConfigureAwait(false);
        await SeedDeclaredTenantsAsync(cancellationToken).ConfigureAwait(false);

        var tenants = await GetTenantsAsync(cancellationToken).ConfigureAwait(false);
        if (tenants.Count == 0)
        {
            logger.LogWarning("No enabled tenants found. Nothing to migrate.");
            return 0;
        }

        var ordered = targets.OrderBy(target => target.Order).ThenBy(target => target.Name, StringComparer.Ordinal).ToList();

        foreach (var tenant in tenants)
        {
            foreach (var target in ordered)
            {
                cancellationToken.ThrowIfCancellationRequested();
                logger.LogInformation(
                    "Migrating {Target} for tenant {TenantId}.", target.Name, tenant.Id);
                await target.MigrateAsync(services, tenant.ConnectionString, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        logger.LogInformation(
            "Migrated {TargetCount} targets across {TenantCount} tenants.", ordered.Count, tenants.Count);

        return tenants.Count;
    }

    private async Task MigrateAdminAsync(CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var admin = scope.ServiceProvider.GetRequiredService<AdminDbContext>();

        logger.LogInformation("Migrating the admin database.");
        await admin.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task SeedDeclaredTenantsAsync(CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var seeder = scope.ServiceProvider.GetRequiredService<ConfiguredTenantSeeder>();

        var seeded = await seeder.SeedAsync(cancellationToken).ConfigureAwait(false);
        if (seeded > 0)
        {
            logger.LogInformation("Seeded {Count} tenants declared in configuration.", seeded);
        }
    }

    private async Task<IReadOnlyList<Tenant>> GetTenantsAsync(CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<ITenantRegistry>();

        return await registry.GetEnabledAsync(cancellationToken).ConfigureAwait(false);
    }
}
