// SAMPLE: delete this file when you build your own module.
using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.ModuleName.Infrastructure;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using Npgsql;
using Respawn;
using Testcontainers.PostgreSql;

namespace ModularMonolith.Modules.ModuleName.IntegrationTests;

/// <summary>
/// One PostgreSQL container for the module's integration tests. The module's own migrations are
/// applied to it, so these tests prove the schema the migration pass produces, not a model EF
/// built in memory. Respawn empties the module's schema between tests.
///
/// Without a reachable Docker daemon the container cannot start. The tests then report that
/// rather than failing, so a machine with no daemon does not look like a broken module.
/// </summary>
public static class ModuleNameDatabase
{
    /// <summary>The image the local dependency stack pins, so the tests meet the same server.</summary>
    public const string Image = "postgres:18-alpine";

    private static PostgreSqlContainer? _container;
    private static Respawner? _respawner;

    /// <summary>The connection string of the running container.</summary>
    public static string ConnectionString =>
        _container?.GetConnectionString()
        ?? throw new InvalidOperationException("The database container is not running.");

    /// <summary>Why the container could not start, or null when it is running.</summary>
    public static string? Unavailable { get; private set; }

    /// <summary>Starts the container and applies the module's migrations.</summary>
    [Before(Assembly)]
    public static async Task StartAsync()
    {
        try
        {
            _container = new PostgreSqlBuilder(Image).Build();
            await _container.StartAsync();
        }
        catch (Exception exception)
        {
            Unavailable = $"No database container: {exception.Message}";
            return;
        }

        await using var context = NewContext();
        await context.Database.MigrateAsync();

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = [ModuleNameDbContext.SchemaName],

            // The module's migrations-history table lives in the module's own schema (ADR-0004),
            // so a reset of that schema would empty it and make the database look unmigrated.
            TablesToIgnore = [new Respawn.Graph.Table(ModuleNameDbContext.SchemaName, "__EFMigrationsHistory")],
        });
    }

    /// <summary>Stops the container.</summary>
    [After(Assembly)]
    public static async Task StopAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    /// <summary>Empties the module's schema, leaving the migrated structure in place.</summary>
    public static async Task ResetAsync()
    {
        if (_respawner is null)
        {
            return;
        }

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await _respawner.ResetAsync(connection);
    }

    /// <summary>A context on the container, configured exactly as the host configures it.</summary>
    /// <returns>The context.</returns>
    public static ModuleNameDbContext NewContext()
    {
        var builder = new DbContextOptionsBuilder<ModuleNameDbContext>();
        ModuleDataAccess.ConfigureOptions(builder, ConnectionString, ModuleNameDbContext.SchemaName);

        return new ModuleNameDbContext(builder.Options);
    }
}
