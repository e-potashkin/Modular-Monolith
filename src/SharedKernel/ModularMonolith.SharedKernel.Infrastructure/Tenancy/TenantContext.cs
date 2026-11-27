using ModularMonolith.SharedKernel.Application.Tenancy;

namespace ModularMonolith.SharedKernel.Infrastructure.Tenancy;

/// <summary>
/// Holds the tenant for one scope. Registered scoped, so a request, a consumed message and one
/// iteration of the migration loop each get their own instance.
/// </summary>
public sealed class TenantContext : ITenantContext
{
    /// <inheritdoc />
    public Tenant? Current { get; private set; }

    /// <inheritdoc />
    public Tenant Require() =>
        Current ?? throw new InvalidOperationException(
            "No tenant is in scope. A tenant-scoped operation ran outside a tenant scope.");

    /// <inheritdoc />
    public void Set(Tenant tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        Current = tenant;
    }
}
