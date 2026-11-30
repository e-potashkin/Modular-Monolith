using System.Diagnostics;
using System.Net;
using Microsoft.Extensions.Logging;
using ModularMonolith.Contracts.Orders.Requests;
using ModularMonolith.Contracts.Orders.Responses;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// T14, AC-01 and AC-08: the three figures spec §6 asks for and the repository did not measure —
/// the p95 of placing an order, the p95 of reading one back, and placement throughput.
///
/// **These publish and do not fail the build, deliberately.** They run on hardware this
/// repository does not control, where a figure moves for reasons unrelated to the change under
/// test. The budgets in §6 are for a person to review, so nothing here asserts on a figure.
/// What is asserted is that the measurement was really taken: the sample counts §6 names, the
/// measured window, and that every request actually succeeded. A run that quietly 400s would
/// otherwise publish a flattering number. Do not "fix" these into gates.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class OrdersPerformanceTests
{
    private const int WarmUp = 20;
    private const int Measured = 200;
    private const int ThroughputConcurrency = 8;

    private static readonly TimeSpan ThroughputWarmUp = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ThroughputWindow = TimeSpan.FromSeconds(30);

    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    /// <summary>
    /// Placement latency: 20 warm-up requests, then 200 measured, each with a caller reference of
    /// its own so every one exercises placement rather than the retry path.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Placement_latency_is_measured_over_twenty_warm_up_and_two_hundred_requests(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var host = await OrdersHttpHost.StartAsync(LogLevel.Warning);

        for (var i = 0; i < WarmUp; i++)
        {
            await PlaceAsync(host, cancellationToken);
        }

        var samples = new List<double>(Measured);
        for (var i = 0; i < Measured; i++)
        {
            var started = Stopwatch.GetTimestamp();
            var status = await PlaceAsync(host, cancellationToken);
            samples.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            await Assert.That(status).IsEqualTo(HttpStatusCode.Created);
        }

        // The count is asserted, the figure is not: a p95 over 200 ms publishes and stays green.
        await Assert.That(samples.Count).IsEqualTo(Measured);
        PerformanceReport.Publish(
            "Latency p95, placing an order",
            $"{Percentile(samples, 0.95):F1} ms",
            "≤ 200 ms",
            $"{WarmUp} warm-up, {Measured} measured, over HTTP");
    }

    /// <summary>
    /// Read latency, in the same shape: 20 warm-up, 200 measured, against one recorded order.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Read_latency_is_measured_over_twenty_warm_up_and_two_hundred_requests(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var host = await OrdersHttpHost.StartAsync(LogLevel.Warning);

        var placed = await host.Client.PostAsJsonAsync("api/v1/orders", NewOrder(), cancellationToken);
        var id = (await placed.Content.ReadFromJsonAsync<PlaceOrderResponse>(cancellationToken))!.Id;

        for (var i = 0; i < WarmUp; i++)
        {
            await host.Client.GetAsync(new Uri($"api/v1/orders/{id}", UriKind.Relative), cancellationToken);
        }

        var samples = new List<double>(Measured);
        for (var i = 0; i < Measured; i++)
        {
            var started = Stopwatch.GetTimestamp();
            using var response = await host.Client.GetAsync(
                new Uri($"api/v1/orders/{id}", UriKind.Relative), cancellationToken);
            samples.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        }

        // The count is asserted, the figure is not: a p95 over 100 ms publishes and stays green.
        await Assert.That(samples.Count).IsEqualTo(Measured);
        PerformanceReport.Publish(
            "Latency p95, fetching one order",
            $"{Percentile(samples, 0.95):F1} ms",
            "≤ 100 ms",
            $"{WarmUp} warm-up, {Measured} measured, over HTTP");
    }

    /// <summary>
    /// Placement throughput: ten seconds of warm-up, then thirty measured at a fixed concurrency.
    /// The window is bounded by a stopwatch deadline rather than by sleeping, so the measured
    /// period is the period in which work was actually done.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Placement_throughput_is_measured_over_a_thirty_second_window(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var host = await OrdersHttpHost.StartAsync(LogLevel.Warning);

        await DriveAsync(host, ThroughputWarmUp, cancellationToken);

        var started = Stopwatch.GetTimestamp();
        var (placements, refusals) = await DriveAsync(host, ThroughputWindow, cancellationToken);
        var elapsed = Stopwatch.GetElapsedTime(started);

        // The measurement is asserted; the figure is not. A throughput below the budget publishes
        // and stays green, because this runs on hardware the repository does not control.
        await Assert.That(elapsed).IsGreaterThanOrEqualTo(ThroughputWindow);
        await Assert.That(refusals).IsEqualTo(0);
        await Assert.That(placements).IsGreaterThan(0);

        var method = $"{ThroughputWarmUp.TotalSeconds:F0} s warm-up, {ThroughputWindow.TotalSeconds:F0} s measured, "
            + $"concurrency {ThroughputConcurrency}";

        PerformanceReport.Publish(
            "Throughput, placing an order",
            $"{placements / elapsed.TotalSeconds:F1} requests per second",
            "≥ 50 per second per instance",
            method);
    }

    /// <summary>
    /// The three figures reach the artifact the build uploads. Without this the suite could
    /// measure everything and publish nothing, and nobody would notice until they went looking.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    [DependsOn(nameof(Placement_latency_is_measured_over_twenty_warm_up_and_two_hundred_requests))]
    [DependsOn(nameof(Read_latency_is_measured_over_twenty_warm_up_and_two_hundred_requests))]
    [DependsOn(nameof(Placement_throughput_is_measured_over_a_thirty_second_window))]
    public async Task The_build_publishes_all_three_figures(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        await Assert.That(File.Exists(PerformanceReport.Path)).IsTrue();
        var report = await File.ReadAllTextAsync(PerformanceReport.Path, cancellationToken);

        await Assert.That(report).Contains("Latency p95, placing an order");
        await Assert.That(report).Contains("Latency p95, fetching one order");
        await Assert.That(report).Contains("Throughput, placing an order");
    }

    /// <summary>Places orders at a fixed concurrency until the window closes, counting both outcomes.</summary>
    /// <param name="host">The host to drive.</param>
    /// <param name="window">How long to drive it.</param>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>How many placements succeeded, and how many did not.</returns>
    private static async Task<(int Placed, int Refused)> DriveAsync(
        OrdersHttpHost host,
        TimeSpan window,
        CancellationToken cancellationToken)
    {
        var deadline = Stopwatch.GetTimestamp();
        var placed = 0;
        var refused = 0;

        async Task WorkAsync()
        {
            while (Stopwatch.GetElapsedTime(deadline) < window)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Both outcomes are counted. A refusal answers far faster than a placement, so
                // dropping them silently would turn a broken run into a flattering figure.
                if (await PlaceAsync(host, cancellationToken) == HttpStatusCode.Created)
                {
                    Interlocked.Increment(ref placed);
                }
                else
                {
                    Interlocked.Increment(ref refused);
                }
            }
        }

        await Task.WhenAll(Enumerable.Range(0, ThroughputConcurrency).Select(_ => WorkAsync()));
        return (placed, refused);
    }

    private static async Task<HttpStatusCode> PlaceAsync(OrdersHttpHost host, CancellationToken cancellationToken)
    {
        using var response = await host.Client.PostAsJsonAsync("api/v1/orders", NewOrder(), cancellationToken);
        return response.StatusCode;
    }

    /// <summary>A placement with a reference nothing has used, so it is never the retry path.</summary>
    /// <returns>The request.</returns>
    private static PlaceOrderRequest NewOrder() =>
        new($"PERF-{Guid.CreateVersion7():N}", [new OrderLineRequest(Guid.CreateVersion7(), 1)]);

    /// <summary>The nearest-rank percentile of a sample set.</summary>
    /// <param name="samples">The measurements, in any order.</param>
    /// <param name="percentile">Between 0 and 1.</param>
    /// <returns>The figure at that rank.</returns>
    private static double Percentile(List<double> samples, double percentile)
    {
        var sorted = samples.Order().ToArray();
        var rank = (int)Math.Ceiling(percentile * sorted.Length);
        return sorted[Math.Clamp(rank - 1, 0, sorted.Length - 1)];
    }
}
