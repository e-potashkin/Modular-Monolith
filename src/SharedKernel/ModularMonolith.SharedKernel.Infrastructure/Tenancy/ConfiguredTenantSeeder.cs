using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Infrastructure.Persistence.Admin;

namespace ModularMonolith.SharedKernel.Infrastructure.Tenancy;

/// <summary>
/// Puts tenants declared in configuration into the registry, so a developer can bring the stack up
/// with something to work against. In a real deployment the registry is populated by whatever
/// provisions tenants and this configuration section is simply absent.
/// </summary>
/// <remarks>
/// This seeder INSERTS ONLY. It never updates an existing row, and in particular never changes a
/// tenant's connection string or its enabled state. That restraint is deliberate: this code runs
/// on every migration pass, so a configuration section that reached a real environment — baked
/// into an image, set through an environment variable, copied in a values file — would otherwise
/// be able to re-enable a tenant that was disabled on purpose, or repoint one tenant at another
/// tenant's database. Neither would raise an error; the next request would simply read the wrong
/// data. To change a declared tenant locally, delete its row and run the pass again.
/// </remarks>
/// <param name="context">The admin database context.</param>
/// <param name="configuration">The application configuration.</param>
/// <param name="logger">Records what was seeded and what was left alone.</param>
public sealed class ConfiguredTenantSeeder(
    AdminDbContext context,
    IConfiguration configuration,
    ILogger<ConfiguredTenantSeeder> logger)
{
    /// <summary>The configuration section holding declared tenants.</summary>
    public const string SectionName = "Tenants";

    /// <summary>Adds every declared tenant that is not already in the registry.</summary>
    /// <param name="cancellationToken">Observed while writing.</param>
    /// <returns>The number of tenants added.</returns>
    public async Task<int> SeedAsync(CancellationToken cancellationToken = default)
    {
        var declared = configuration.GetSection(SectionName).Get<TenantRecord[]>() ?? [];
        if (declared.Length == 0)
        {
            return 0;
        }

        var added = 0;

        foreach (var tenant in declared)
        {
            var exists = await context.Tenants
                .AsNoTracking()
                .AnyAsync(existing => existing.Id == tenant.Id, cancellationToken)
                .ConfigureAwait(false);

            if (exists)
            {
                logger.LogInformation(
                    "Declared tenant {TenantId} is already registered. Leaving it untouched: this "
                    + "seeder never changes an existing tenant's connection string or enabled state.",
                    tenant.Id);
                continue;
            }

            context.Tenants.Add(tenant);
            added++;
            logger.LogInformation("Declared tenant {TenantId} added to the registry.", tenant.Id);
        }

        if (added > 0)
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return added;
    }
}
