using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;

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
    /// Points the context at one database and puts its migrations-history table in the owning
    /// module's schema, under EF Core's default name. Two contexts in one database, each with its
    /// history table in its own schema, track their migrations independently — verified against
    /// EF Core 11 and the PostgreSQL provider 11, sequentially and concurrently.
    /// </summary>
    /// <param name="builder">The options builder to configure.</param>
    /// <param name="connectionString">The tenant's connection string.</param>
    /// <param name="schema">The owning schema.</param>
    public static void ConfigureOptions(DbContextOptionsBuilder builder, string connectionString, string schema)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseNpgsql(connectionString, npgsql =>
            npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema));
    }
}
