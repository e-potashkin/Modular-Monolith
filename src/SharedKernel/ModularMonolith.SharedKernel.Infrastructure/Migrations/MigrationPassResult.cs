namespace ModularMonolith.SharedKernel.Infrastructure.Migrations;

/// <summary>One tenant that could not be migrated, and why.</summary>
/// <param name="TenantId">The tenant that failed.</param>
/// <param name="Target">The migration target being applied when it failed.</param>
/// <param name="Message">The failure, as reported by the provider.</param>
public sealed record TenantMigrationFailure(string TenantId, string Target, string Message);

/// <summary>The outcome of one migration pass.</summary>
/// <param name="Succeeded">The tenants migrated to the latest version.</param>
/// <param name="Failed">The tenants that could not be migrated.</param>
public sealed record MigrationPassResult(
    IReadOnlyList<string> Succeeded,
    IReadOnlyList<TenantMigrationFailure> Failed)
{
    /// <summary>Whether every tenant reached the latest version.</summary>
    public bool IsComplete => Failed.Count == 0;
}

/// <summary>
/// Thrown when the very first tenant fails. A failure with no prior success is almost always
/// systemic — a defective migration, not a sick tenant — so the pass stops before it is attempted
/// against the rest of the estate.
/// </summary>
/// <param name="tenantId">The tenant that failed.</param>
/// <param name="target">The migration target being applied.</param>
/// <param name="innerException">The underlying failure.</param>
public sealed class SystemicMigrationFailureException(
    string tenantId,
    string target,
    Exception innerException)
    : Exception(
        $"Migration of '{target}' failed for the first tenant '{tenantId}'. " +
        "No tenant has been migrated, so this is treated as a systemic failure and the pass stopped.",
        innerException)
{
    /// <summary>The tenant that failed.</summary>
    public string TenantId { get; } = tenantId;

    /// <summary>The migration target being applied.</summary>
    public string Target { get; } = target;
}
