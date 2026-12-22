using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Catalog.Infrastructure;
using ModularMonolith.Modules.Catalog.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using Npgsql;
using Respawn;
using Testcontainers.PostgreSql;

namespace ModularMonolith.Modules.Catalog.IntegrationTests;

/// <summary>
/// One PostgreSQL container for the module's integration tests. Respawn empties the module's
/// schema between tests.
///
/// The schema comes from the module's own migrations, so these tests prove what the migration pass
/// produces rather than a model EF built in memory.
///
/// Without a reachable Docker daemon the container cannot start. The tests then report that
/// rather than failing, so a machine with no daemon does not look like a broken module. Only an
/// unreachable daemon counts: a wrong image, a registry failure or a misconfiguration must fail
/// loudly, or the one suite that proves the migrated schema would go green while proving nothing.
/// Setting <c>REQUIRE_DATABASE=1</c> forbids skipping outright; the automated build sets it.
/// </summary>
public static class CatalogDatabase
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

        await context.Database.MigrateAsync(cancellationToken);

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = [CatalogDbContext.SchemaName],

            // The module's migrations-history table lives in the module's own schema (ADR-0004),
            // so a reset of that schema would empty it and make the database look unmigrated.
            TablesToIgnore = [new Respawn.Graph.Table(CatalogDbContext.SchemaName, "__EFMigrationsHistory")],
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

    /// <summary>Each stored product's identifier and row version, to see whether anything wrote to it.</summary>
    /// <param name="cancellationToken">Observed while the rows are read.</param>
    /// <returns>One <c>id:xmin</c> per product.</returns>
    public static async Task<List<string>> RowVersionsAsync(CancellationToken cancellationToken)
    {
        await using var context = NewContext();
        return await context.Database
            .SqlQueryRaw<string>("""SELECT "Id" || ':' || xmin AS "Value" FROM catalog.products""")
            .ToListAsync(cancellationToken);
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

    /// <summary>A context on the container, configured exactly as the host configures it.</summary>
    /// <returns>The context.</returns>
    public static CatalogDbContext NewContext()
    {
        var builder = new DbContextOptionsBuilder<CatalogDbContext>();
        ModuleDataAccess.ConfigureOptions(builder, ConnectionString, CatalogDbContext.SchemaName);

        return new CatalogDbContext(builder.Options);
    }
}
