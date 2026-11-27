using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Infrastructure.Persistence.Admin;

namespace ModularMonolith.SharedKernel.Infrastructure.Tenancy;

/// <summary>
/// Puts the tenants declared in configuration into the registry. This exists so a developer can
/// bring the stack up with a tenant to work against; in a real deployment the registry is
/// populated by whatever provisions tenants, and the configuration section is simply absent.
/// </summary>
/// <param name="context">The admin database context.</param>
/// <param name="configuration">The application configuration.</param>
/// <param name="logger">Records what was seeded.</param>
public sealed class ConfiguredTenantSeeder(
    AdminDbContext context,
    IConfiguration configuration,
    ILogger<ConfiguredTenantSeeder> logger)
{
    /// <summary>The configuration section holding declared tenants.</summary>
    public const string SectionName = "Tenants";

    /// <summary>Adds or updates every declared tenant. Tenants absent from configuration are left alone.</summary>
    /// <param name="cancellationToken">Observed while writing.</param>
    /// <returns>The number of tenants added or updated.</returns>
    public async Task<int> SeedAsync(CancellationToken cancellationToken = default)
    {
        var declared = configuration.GetSection(SectionName).Get<TenantRecord[]>() ?? [];
        if (declared.Length == 0)
        {
            return 0;
        }

        foreach (var tenant in declared)
        {
            var existing = await context.Tenants
                .FirstOrDefaultAsync(t => t.Id == tenant.Id, cancellationToken)
                .ConfigureAwait(false);

            if (existing is null)
            {
                context.Tenants.Add(tenant);
                logger.LogInformation("Declared tenant {TenantId} added to the registry.", tenant.Id);
            }
            else
            {
                existing.Name = tenant.Name;
                existing.ConnectionString = tenant.ConnectionString;
                existing.IsEnabled = tenant.IsEnabled;
                logger.LogInformation("Declared tenant {TenantId} updated.", tenant.Id);
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return declared.Length;
    }
}
