namespace ModularMonolith.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// The database schemas. One schema per module, plus <see cref="Core"/> for the platform tables
/// no single module owns. A module never maps a table outside its own schema.
/// </summary>
public static class Schemas
{
    /// <summary>Platform tables: the tenant registry, the outbox, the inbox, scheduled jobs.</summary>
    public const string Core = "core";

    /// <summary>
    /// The migrations-history table name for a module's schema. Each context gets a distinct
    /// table NAME as well as a distinct schema, because the provider's existence check has been
    /// reported to match the table in any schema — see docs/adr/0004-module-owned-migrations.md.
    /// </summary>
    /// <param name="schema">The module's schema.</param>
    /// <returns>The history table name to configure for that module's context.</returns>
    public static string HistoryTableFor(string schema)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        return $"__migrations_history_{schema}";
    }
}
