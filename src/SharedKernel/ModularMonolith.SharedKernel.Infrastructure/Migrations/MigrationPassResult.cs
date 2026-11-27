namespace ModularMonolith.SharedKernel.Infrastructure.Migrations;

/// <summary>The outcome of one migration pass.</summary>
/// <param name="Succeeded">The targets applied to the database.</param>
/// <param name="Failed">The targets that could not be applied.</param>
public sealed record MigrationPassResult(
    IReadOnlyList<string> Succeeded,
    IReadOnlyList<MigrationFailure> Failed)
{
    /// <summary>Whether every target was applied.</summary>
    public bool IsComplete => Failed.Count == 0;
}
