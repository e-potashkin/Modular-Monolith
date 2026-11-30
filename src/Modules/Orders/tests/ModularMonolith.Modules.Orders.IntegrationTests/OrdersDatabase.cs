using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using Npgsql;
using Respawn;
using Testcontainers.PostgreSql;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// One PostgreSQL container for the module's integration tests. Respawn empties the module's
/// schema between tests.
///
/// The schema comes from the module's own migrations once it has any, so these tests prove what
/// the migration pass produces rather than a model EF built in memory. A freshly generated module
/// has none — the generator does not know the schema its author is about to design — and until
/// the first migration exists the schema is created from the model instead. The mapping is proved
/// either way; only the migration itself is not.
///
/// Without a reachable Docker daemon the container cannot start. The tests then report that
/// rather than failing, so a machine with no daemon does not look like a broken module. Only an
/// unreachable daemon counts: a wrong image, a registry failure or a misconfiguration must fail
/// loudly, or the one suite that proves the migrated schema would go green while proving nothing.
/// Setting <c>REQUIRE_DATABASE=1</c> forbids skipping outright; the automated build sets it.
/// </summary>
public static class OrdersDatabase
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

    /// <summary>Starts the container and builds the module's schema on it.</summary>
    /// <param name="cancellationToken">Observed while the container starts and the schema is built.</param>
    [Before(Assembly)]
    public static async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            _container = new PostgreSqlBuilder(Image).Build();
            await _container.StartAsync(cancellationToken);
        }
        catch (Exception exception) when (IsDaemonUnreachable(exception) && !DatabaseRequired)
        {
            Unavailable = $"No reachable Docker daemon, so these tests did not run: {exception.Message}";
            return;
        }

        await using var context = NewContext();

        // Migrate when the module has a migration, create from the model when it has none. A
        // generated module starts with none on purpose, and the choice is read from the assembly
        // rather than configured, so the author switches these tests to the migrated schema by
        // creating their first migration and nothing else.
        if (context.Database.GetMigrations().Any())
        {
            await context.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await context.Database.EnsureCreatedAsync(cancellationToken);
        }

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = [OrdersDbContext.SchemaName],

            // The module's migrations-history table lives in the module's own schema (ADR-0004),
            // so a reset of that schema would empty it and make the database look unmigrated.
            // Naming a table the module does not have yet is harmless: Respawn filters the graph
            // it reads from the server, and a table that is not there is simply not in it.
            TablesToIgnore = [new Respawn.Graph.Table(OrdersDbContext.SchemaName, "__EFMigrationsHistory")],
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

    /// <summary>Skips the calling test when no database container is running, naming the reason.</summary>
    public static void SkipIfUnavailable()
    {
        if (Unavailable is { } reason)
        {
            Skip.Test(reason);
        }
    }

    /// <summary>Empties the module's schema, leaving the migrated structure in place.</summary>
    /// <param name="cancellationToken">Observed while the reset runs.</param>
    public static async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        if (_respawner is null)
        {
            return;
        }

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await _respawner.ResetAsync(connection);
    }

    /// <summary>
    /// True when the environment forbids skipping these tests. The automated build sets it, so a
    /// container that fails to start there is a failure rather than a silent pass.
    /// </summary>
    private static bool DatabaseRequired =>
        Environment.GetEnvironmentVariable("REQUIRE_DATABASE") is "1" or "true";

    /// <summary>
    /// Whether the daemon itself could not be reached, as opposed to the container failing for a
    /// reason worth reporting — a wrong image, a registry refusal, a resource limit.
    /// </summary>
    /// <param name="exception">The failure the container builder raised.</param>
    /// <returns>True when nothing was listening.</returns>
    private static bool IsDaemonUnreachable(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            // Not TimeoutException: Testcontainers raises that when the container STARTED and its
            // wait strategy never completed — a resource limit, or an image that never becomes
            // ready. That is a failure worth reporting, not an absent daemon, and treating it as
            // one is the silent pass this predicate exists to prevent.
            if (current is System.Net.Sockets.SocketException)
            {
                return true;
            }

            if (current.Message.Contains("Docker is either not running", StringComparison.OrdinalIgnoreCase)
                || current.Message.Contains("Cannot connect to the Docker daemon", StringComparison.OrdinalIgnoreCase)
                || current.Message.Contains("docker daemon is not running", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Runs a raw SQL query on the container and materialises its single-column rows.</summary>
    /// <typeparam name="T">The type of the column the query returns.</typeparam>
    /// <param name="sql">The query to run.</param>
    /// <param name="cancellationToken">Observed while the query runs.</param>
    /// <returns>The rows the query returned.</returns>
    public static async Task<List<T>> QueryAsync<T>(string sql, CancellationToken cancellationToken)
    {
        await using var context = NewContext();

        return await context.Database.SqlQueryRaw<T>(sql).ToListAsync(cancellationToken);
    }

    /// <summary>A context on the container, configured exactly as the host configures it.</summary>
    /// <returns>The context.</returns>
    public static OrdersDbContext NewContext()
    {
        var builder = new DbContextOptionsBuilder<OrdersDbContext>();
        ModuleDataAccess.ConfigureOptions(builder, ConnectionString, OrdersDbContext.SchemaName);

        return new OrdersDbContext(builder.Options);
    }
}
