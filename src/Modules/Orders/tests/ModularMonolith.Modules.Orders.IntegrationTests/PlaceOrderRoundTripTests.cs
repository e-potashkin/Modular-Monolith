using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.TestUtilities;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// The round-trip budget for an order command, made measurable. It counts round trips
/// and not statements: the batched insert carries every line in one command.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class PlaceOrderRoundTripTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    /// <summary>
    /// A placement: one write for the order and its lines.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_placement_makes_one_round_trip(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var counter = new RoundTripCounter();
        await using var harness = PlaceOrderHarness.Create(CountingOptions<OrdersDbContext>.Register(counter));

        counter.Reset();
        var result = await harness.PlaceAsync(TransitionTestKit.SeedLines, cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(counter.RoundTrips).IsEqualTo(1);
    }

    /// <summary>
    /// The same placement with ten lines instead of two. Counting statements would grow with the
    /// data; counting round trips does not, because the insert is one batched command.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_placement_with_more_lines_still_makes_one_round_trip(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var counter = new RoundTripCounter();
        await using var harness = PlaceOrderHarness.Create(CountingOptions<OrdersDbContext>.Register(counter));
        var lines = Enumerable.Range(1, 10)
            .Select(index => OrderLine.Create(Guid.CreateVersion7(), Quantity.Create(index).Value, FakeProductAvailabilityService.Price).Value)
            .ToArray();

        counter.Reset();
        var result = await harness.PlaceAsync(lines, cancellationToken);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(counter.RoundTrips).IsEqualTo(1);
    }

    /// <summary>A refused order leaves nothing behind, and neither the database nor the Catalog is asked.</summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_refused_placement_makes_no_round_trip_and_asks_the_catalog_nothing(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var counter = new RoundTripCounter();
        await using var harness = PlaceOrderHarness.Create(CountingOptions<OrdersDbContext>.Register(counter));

        var result = await harness.PlaceAsync([], cancellationToken);

        await Assert.That(counter.RoundTrips).IsEqualTo(0);
        await Assert.That(result.IsError).IsTrue();
        await Assert.That(harness.Catalog.Questions).IsEmpty();
        await Assert.That(await PlaceOrderHarness.StoredAsync(cancellationToken)).IsEmpty();
    }
}
