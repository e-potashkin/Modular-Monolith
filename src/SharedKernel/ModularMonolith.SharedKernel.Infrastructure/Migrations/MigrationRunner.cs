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
    /// Runs the whole pass: the admin database, then the declared tenants, then every target
    /// against every enabled tenant.
    /// </summary>
    /// <param name="cancellationToken">Observed between targets.</param>
    /// <returns>Which tenants reached the latest version and which did not.</returns>
    /// <exception cref="SystemicMigrationFailureException">The first tenant failed.</exception>
    public async Task<MigrationPassResult> RunAsync(CancellationToken cancellationToken = default)
    {
        await MigrateAdminAsync(cancellationToken).ConfigureAwait(false);
        await SeedDeclaredTenantsAsync(cancellationToken).ConfigureAwait(false);

        var tenants = await GetTenantsAsync(cancellationToken).ConfigureAwait(false);
        if (tenants.Count == 0)
        {
            logger.LogWarning("No enabled tenants found. Nothing to migrate.");
            return new MigrationPassResult([], []);
        }

        return await RunForTenantsAsync(tenants, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Applies every target to every given tenant, under the failure policy.
    /// </summary>
    /// <remarks>
    /// THE FAILURE POLICY. Two different failures wear one name here. A SYSTEMIC failure — a
    /// defective migration, a code error — fails for every tenant, so attempting it across the
    /// estate only spreads the damage. A PER-TENANT failure — an unreachable database, data that
    /// violates a new constraint — affects one tenant, and stopping the pass would strand every
    /// healthy tenant behind it.
    ///
    /// They are told apart by a cheap heuristic: a failure with NO prior success is treated as
    /// systemic and stops the pass at once, before anything has been applied anywhere. A failure
    /// AFTER at least one tenant has succeeded is treated as per-tenant: it is recorded, the pass
    /// continues with the remaining tenants, and the caller exits non-zero with a per-tenant
    /// report.
    ///
    /// The heuristic is not classification. A systemic failure that happens to spare the first
    /// tenant will still be attempted against the rest.
    ///
    /// This policy assumes BACKWARD-COMPATIBLE migrations, because between a partial failure and
    /// its fix the estate is mixed: some tenants on the new schema, some on the old, one
    /// application version serving both. A migration that drops or renames a column breaks the
    /// tenants that have not migrated. Expand first, contract in a later release.
    /// </remarks>
    /// <param name="tenants">The tenants to migrate, in the order they should be attempted.</param>
    /// <param name="cancellationToken">Observed between targets.</param>
    /// <returns>Which tenants reached the latest version and which did not.</returns>
    /// <exception cref="SystemicMigrationFailureException">The first tenant failed.</exception>
    public async Task<MigrationPassResult> RunForTenantsAsync(
        IReadOnlyList<Tenant> tenants,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tenants);

        var ordered = targets
            .OrderBy(target => target.Order)
            .ThenBy(target => target.Name, StringComparer.Ordinal)
            .ToList();

        var succeeded = new List<string>();
        var failed = new List<TenantMigrationFailure>();

        foreach (var tenant in tenants)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var current = string.Empty;
            try
            {
                foreach (var target in ordered)
                {
                    current = target.Name;
                    logger.LogInformation(
                        "Migrating {Target} for tenant {TenantId}.", target.Name, tenant.Id);
                    await target.MigrateAsync(services, tenant.ConnectionString, cancellationToken)
                        .ConfigureAwait(false);
                }

                succeeded.Add(tenant.Id);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (succeeded.Count == 0)
                {
                    logger.LogCritical(
                        ex,
                        "Migrating {Target} failed for the first tenant {TenantId}. Treating this as "
                        + "systemic and stopping before any other tenant is touched.",
                        current,
                        tenant.Id);

                    throw new SystemicMigrationFailureException(tenant.Id, current, ex);
                }

                logger.LogError(
                    ex,
                    "Migrating {Target} failed for tenant {TenantId}. {Succeeded} tenants have already "
                    + "succeeded, so this is treated as a per-tenant failure and the pass continues.",
                    current,
                    tenant.Id,
                    succeeded.Count);

                failed.Add(new TenantMigrationFailure(tenant.Id, current, ex.Message));
            }
        }

        logger.LogInformation(
            "Migration pass finished. Succeeded: {Succeeded}. Failed: {Failed}.",
            succeeded.Count,
            failed.Count);

        return new MigrationPassResult(succeeded, failed);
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
