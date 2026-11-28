namespace ModularMonolith.SharedKernel.Infrastructure.Migrations;

/// <summary>
/// Thrown when the very first target fails. A failure with no prior success is almost always
/// systemic — a defective migration or an unreachable database — so the pass stops before it is
/// attempted against the remaining targets.
/// </summary>
/// <param name="target">The migration target being applied.</param>
/// <param name="innerException">The underlying failure.</param>
public sealed class SystemicMigrationFailureException(string target, Exception innerException)
    : Exception(
        $"Migration of '{target}' failed as the first target. " +
        "Nothing has been applied, so this is treated as a systemic failure and the pass stopped.",
        innerException)
{
    /// <summary>The migration target being applied.</summary>
    public string Target { get; } = target;
}
