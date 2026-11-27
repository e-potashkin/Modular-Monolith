namespace ModularMonolith.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// The database schemas. One schema per module, plus <see cref="Core"/> for the platform tables
/// no single module owns. A module never maps a table outside its own schema.
/// </summary>
public static class Schemas
{
    /// <summary>Platform tables: the outbox, and later the inbox and scheduled jobs.</summary>
    public const string Core = "core";
}
