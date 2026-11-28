namespace ModularMonolith.SharedKernel.Infrastructure.Migrations;

/// <summary>One migration target that could not be applied, and why.</summary>
/// <param name="Target">The migration target that failed.</param>
/// <param name="Message">The failure, as reported by the provider.</param>
public sealed record MigrationFailure(string Target, string Message);
