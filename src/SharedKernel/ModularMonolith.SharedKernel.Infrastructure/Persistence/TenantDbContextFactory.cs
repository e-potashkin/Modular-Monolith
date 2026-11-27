using Microsoft.EntityFrameworkCore;

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Builds a context against one tenant's database, applying the module's schema-specific
/// migrations-history table.
/// </summary>
/// <typeparam name="TContext">The context built.</typeparam>
/// <param name="schema">The schema whose history table this context uses.</param>
public sealed class TenantDbContextFactory<TContext>(string schema) : ITenantDbContextFactory<TContext>
    where TContext : DbContext
{
    /// <inheritdoc />
    public TContext Create(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        var builder = new DbContextOptionsBuilder<TContext>();
        ConfigureOptions(builder, connectionString, schema);

        return (TContext)Activator.CreateInstance(typeof(TContext), builder.Options)!;
    }

    /// <summary>
    /// Points the context at one database and gives it a history table that is distinct in BOTH
    /// name and schema. The distinct NAME is deliberate: the provider's history-table existence
    /// check has been reported to match the table in any schema, which would make one module
    /// believe another module's migrations were its own.
    /// </summary>
    /// <param name="builder">The options builder to configure.</param>
    /// <param name="connectionString">The tenant's connection string.</param>
    /// <param name="schema">The owning schema.</param>
    public static void ConfigureOptions(DbContextOptionsBuilder builder, string connectionString, string schema)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseNpgsql(connectionString, npgsql =>
            npgsql.MigrationsHistoryTable(Schemas.HistoryTableFor(schema), schema));
    }
}
