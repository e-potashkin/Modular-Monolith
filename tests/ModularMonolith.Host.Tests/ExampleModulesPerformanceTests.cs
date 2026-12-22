using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace ModularMonolith.Host.Tests;

/// <summary>
/// The latency figures the two example modules publish, over HTTP in the real host, so placing an
/// order includes the Catalog's real read.
///
/// **These publish and do not fail the build, deliberately.** They run on hardware this repository
/// does not control. What is asserted is that every request succeeded, because a run that quietly
/// answers errors would publish a flattering number. Do not turn a budget into a gate.
/// </summary>
[NotInParallel]
public sealed class ExampleModulesPerformanceTests
{
    private const int WarmUp = 20;
    private const int Measured = 200;
    private const int StoredProducts = 10_000;
    private const int PageSize = 50;

    [Test]
    public async Task The_four_latency_figures_are_published(CancellationToken cancellationToken)
    {
        ExampleModulesHost.SkipIfUnavailable();
        await SeedProductsAsync(cancellationToken);
        await using var factory = QuietHost();
        using var client = factory.CreateClient();
        var product = await ExampleModulesHost.AddProductAsync(client, cancellationToken);
        var order = await ExampleModulesHost.PlaceOrderAsync(client, cancellationToken, product);

        await MeasureAsync(
            "Latency p95, placing an order",
            "≤ 200 ms",
            _ => ExampleModulesHost.PlaceOrderAsync(client, cancellationToken, product));
        await MeasureAsync("Latency p95, reading one order", "≤ 100 ms", _ => ReadAsync($"api/v1/orders/{order}"));
        await MeasureAsync("Latency p95, reading one product", "≤ 100 ms", _ => ReadAsync($"api/v1/products/{product}"));

        // A different page each time, so the figure covers the whole list and not its first page.
        await MeasureAsync(
            $"Latency p95, listing {PageSize} of {StoredProducts} products",
            "≤ 150 ms",
            index => ReadAsync($"api/v1/products?page={index + 1}&pageSize={PageSize}"));

        var report = await File.ReadAllTextAsync(PerformanceReport.Path, cancellationToken);
        await Assert.That(report.Split('\n').Count(line => line.StartsWith("| Latency p95", StringComparison.Ordinal))).IsEqualTo(4);

        async Task ReadAsync(string path)
        {
            using var response = await client.GetAsync(new Uri(path, UriKind.Relative), cancellationToken);
            response.EnsureSuccessStatusCode();
        }
    }

    private static async Task MeasureAsync(string figure, string budget, Func<int, Task> request)
    {
        for (var index = 0; index < WarmUp; index++)
        {
            await request(index);
        }

        var samples = new double[Measured];
        for (var index = 0; index < Measured; index++)
        {
            var started = Stopwatch.GetTimestamp();
            await request(index);
            samples[index] = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        }

        // The nearest-rank percentile.
        Array.Sort(samples);
        var p95 = samples[(int)Math.Ceiling(0.95 * Measured) - 1];
        PerformanceReport.Publish(figure, $"{p95:F1} ms", budget, $"{WarmUp} warm-up, {Measured} measured, over HTTP");
    }

    /// <summary>A host that logs warnings only: a line per request would measure console writes.</summary>
    private static WebApplicationFactory<Program> QuietHost() =>
        ExampleModulesHost.Create().WithWebHostBuilder(builder => builder
            .UseSetting("Serilog:MinimumLevel:Default", "Warning")
            .UseSetting("Serilog:MinimumLevel:Override:Microsoft.AspNetCore", "Warning")
            .UseSetting("Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command", "Warning"));

    // One statement rather than ten thousand requests. It names the columns because this project
    // can name no module type.
    private static async Task SeedProductsAsync(CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(ExampleModulesHost.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO catalog.products ("Id", "Name", "Price", "Status")
            SELECT gen_random_uuid(), 'Product ' || lpad(number::text, 5, '0'), 9.99, 0
            FROM generate_series(1, @count) AS number;
            ANALYZE catalog.products;
            """,
            connection);
        command.Parameters.AddWithValue("count", StoredProducts);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
