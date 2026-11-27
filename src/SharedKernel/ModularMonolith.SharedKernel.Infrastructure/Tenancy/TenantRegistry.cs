using Microsoft.EntityFrameworkCore;
using ModularMonolith.SharedKernel.Application.Tenancy;
using ModularMonolith.SharedKernel.Infrastructure.Persistence.Admin;

namespace ModularMonolith.SharedKernel.Infrastructure.Tenancy;

/// <summary>Reads the tenant registry from the admin database.</summary>
/// <param name="context">The admin database context.</param>
public sealed class TenantRegistry(AdminDbContext context) : ITenantRegistry
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<Tenant>> GetEnabledAsync(CancellationToken cancellationToken = default)
    {
        var records = await context.Tenants
            .AsNoTracking()
            .Where(tenant => tenant.IsEnabled)
            .OrderBy(tenant => tenant.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. records.Select(record => new Tenant(record.Id, record.Name, record.ConnectionString))];
    }

    /// <inheritdoc />
    public async Task<Tenant?> FindAsync(string tenantId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        var record = await context.Tenants
            .AsNoTracking()
            .FirstOrDefaultAsync(
                tenant => tenant.Id == tenantId && tenant.IsEnabled,
                cancellationToken)
            .ConfigureAwait(false);

        return record is null ? null : new Tenant(record.Id, record.Name, record.ConnectionString);
    }
}
