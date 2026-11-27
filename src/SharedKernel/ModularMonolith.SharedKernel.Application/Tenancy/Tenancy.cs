namespace ModularMonolith.SharedKernel.Application.Tenancy;

/// <summary>One tenant and the database that holds its data.</summary>
/// <param name="Id">The tenant's stable identifier, as it arrives on a request.</param>
/// <param name="Name">A human-readable name, for logs and diagnostics.</param>
/// <param name="ConnectionString">The connection string for this tenant's database.</param>
public sealed record Tenant(string Id, string Name, string ConnectionString);

/// <summary>
/// The tenant the current operation acts for. Registered scoped: a request, a consumed message or
/// one iteration of the migration loop each get their own.
/// </summary>
public interface ITenantContext
{
    /// <summary>The current tenant, or <see langword="null"/> outside any tenant's scope.</summary>
    Tenant? Current { get; }

    /// <summary>The current tenant, or a failure when the operation requires one and none is set.</summary>
    /// <returns>The current tenant.</returns>
    /// <exception cref="InvalidOperationException">No tenant is in scope.</exception>
    Tenant Require();

    /// <summary>Enters a tenant's scope.</summary>
    /// <param name="tenant">The tenant to act for.</param>
    void Set(Tenant tenant);
}

/// <summary>Lists the tenants the service serves and resolves one by its identifier.</summary>
public interface ITenantRegistry
{
    /// <summary>Lists every enabled tenant. The migration runner walks this list.</summary>
    /// <param name="cancellationToken">Observed while reading.</param>
    /// <returns>The enabled tenants.</returns>
    Task<IReadOnlyList<Tenant>> GetEnabledAsync(CancellationToken cancellationToken = default);

    /// <summary>Finds one tenant by its identifier.</summary>
    /// <param name="tenantId">The identifier carried by the request.</param>
    /// <param name="cancellationToken">Observed while reading.</param>
    /// <returns>The tenant, or <see langword="null"/> when no enabled tenant has that identifier.</returns>
    Task<Tenant?> FindAsync(string tenantId, CancellationToken cancellationToken = default);
}
