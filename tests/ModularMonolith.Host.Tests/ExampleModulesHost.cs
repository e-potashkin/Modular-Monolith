using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModularMonolith.SharedKernel.Infrastructure.Migrations;
using Testcontainers.PostgreSql;

namespace ModularMonolith.Host.Tests;

/// <summary>
/// The real host with every module it references, on one PostgreSQL container that the real
/// migration pass prepared. It names no module type: the generator's checks compile this project
/// in a copy of the repository that has no module.
///
/// Without a reachable Docker daemon the tests report that they did not run. Setting
/// <c>REQUIRE_DATABASE=1</c> forbids that; the automated build sets it.
/// </summary>
internal static class ExampleModulesHost
{
    private static PostgreSqlContainer? _container;
    private static string? _unavailable;

    /// <summary>The connection string of the migrated database.</summary>
    public static string ConnectionString =>
        _container?.GetConnectionString()
        ?? throw new InvalidOperationException("The database container is not running.");

    /// <summary>What the migration pass over the empty database applied, in the order it applied it.</summary>
    public static MigrationPassResult? Pass { get; private set; }

    /// <summary>Starts the container and runs the migration pass on the empty database.</summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running start.</returns>
    public static async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            _container = new PostgreSqlBuilder("postgres:18-alpine").Build();
            await _container.StartAsync(cancellationToken);
        }
        catch (Exception exception) when (IsDaemonUnreachable(exception) && !DatabaseRequired)
        {
            _unavailable = $"No reachable Docker daemon, so these tests did not run: {exception.Message}";
            return;
        }

        await using var factory = Create();
        Pass = await factory.Services.GetRequiredService<MigrationRunner>().RunAsync(cancellationToken);
    }

    /// <summary>Stops the container.</summary>
    /// <returns>The running stop.</returns>
    public static async Task StopAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    /// <summary>Skips the calling test when no database is running, naming the reason.</summary>
    public static void SkipIfUnavailable()
    {
        if (_unavailable is { } reason)
        {
            Skip.Test(reason);
        }
    }

    /// <summary>The host on the container's database.</summary>
    /// <param name="configureServices">Runs last, so a test can replace a registration.</param>
    /// <returns>The host, not yet started.</returns>
    public static WebApplicationFactory<Program> Create(Action<IServiceCollection>? configureServices = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Postgres", ConnectionString);
            builder.ConfigureServices(services => configureServices?.Invoke(services));
        });

    private static bool DatabaseRequired =>
        Environment.GetEnvironmentVariable("REQUIRE_DATABASE") is "1" or "true";

    // Only an absent daemon counts. A wrong image or a container that never becomes ready is a
    // failure worth reporting.
    private static bool IsDaemonUnreachable(Exception? exception) =>
        exception is not null
        && (exception is System.Net.Sockets.SocketException
            || exception.Message.Contains("Docker is either not running", StringComparison.OrdinalIgnoreCase)
            || exception.Message.Contains("Cannot connect to the Docker daemon", StringComparison.OrdinalIgnoreCase)
            || IsDaemonUnreachable(exception.InnerException));
}
