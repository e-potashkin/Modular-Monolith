using System.ComponentModel.DataAnnotations;

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence.Admin;

/// <summary>
/// One row of the tenant registry. The registry lives in the admin database, which is the one
/// database that is not per-tenant: it is what tells the service which tenant databases exist.
/// </summary>
public sealed class TenantRecord
{
    /// <summary>The tenant's stable identifier, as it arrives on a request.</summary>
    [MaxLength(64)]
    public required string Id { get; set; }

    /// <summary>A human-readable name, for logs and diagnostics.</summary>
    [MaxLength(256)]
    public required string Name { get; set; }

    /// <summary>The connection string for this tenant's database.</summary>
    [MaxLength(1024)]
    public required string ConnectionString { get; set; }

    /// <summary>Whether the tenant is served. Disabled tenants are skipped by the migration runner.</summary>
    public bool IsEnabled { get; set; } = true;
}
