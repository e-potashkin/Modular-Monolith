using ModularMonolith.Modules.Orders.Domain.Entities;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// Placement against a real server and the real domain-event dispatcher. Every assertion reads
/// state back through a context of its own.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class PlaceOrderHandlerTests
{
    private static readonly OrderLine First = new(Guid.Parse("11111111-aaaa-4aaa-8aaa-000000000001"), 2);
    private static readonly OrderLine Second = new(Guid.Parse("11111111-aaaa-4aaa-8aaa-000000000002"), 5);

    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task Placing_records_the_order_with_its_lines_and_the_systems_moment(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();

        var result = await harness.PlaceAsync([First, Second], cancellationToken);

        var stored = (await PlaceOrderHarness.StoredAsync(cancellationToken)).Single();
        await Assert.That(result.IsError).IsFalse();
        await Assert.That(stored.Id).IsEqualTo(result.Value);
        await Assert.That(stored.PlacedOn.ToUnixTimeMilliseconds()).IsEqualTo(PlaceOrderHarness.Now.ToUnixTimeMilliseconds());
        await Assert.That(stored.Status).IsEqualTo(OrderStatus.Placed);
        await Assert.That(stored.Lines).IsEquivalentTo([First, Second]);
    }

    [Test]
    public async Task Product_identifiers_are_recorded_as_given_and_resolved_against_nothing(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();

        // Not version 7, and naming nothing this service holds: the module has no product data to check.
        OrderLine[] lines = [new(Guid.NewGuid(), 4), new(Guid.NewGuid(), 9)];

        var result = await harness.PlaceAsync(lines, cancellationToken);

        var stored = (await PlaceOrderHarness.StoredAsync(cancellationToken)).Single();
        await Assert.That(result.IsError).IsFalse();
        await Assert.That(stored.Lines).IsEquivalentTo(lines);
    }

    [Test]
    public async Task Placing_delivers_the_placed_event_to_its_handlers_after_the_commit(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();

        var result = await harness.PlaceAsync([First, Second], cancellationToken);

        // The handler must not open an explicit transaction around the insert: the dispatcher defers
        // while one is open, and the event would never reach these handlers.
        var call = harness.Probe.Calls.Single();
        await Assert.That(call.OrderId).IsEqualTo(result.Value);
        await Assert.That(call.LineCount).IsEqualTo(2);
        await Assert.That(call.RowCommittedAndVisible).IsTrue();
    }

    /// <summary>ADR-0006: placement is not safe to retry, and the module says so rather than hiding it.</summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task The_same_placement_twice_stores_two_orders(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();

        var first = await harness.PlaceAsync([First, Second], cancellationToken);
        var second = await harness.PlaceAsync([First, Second], cancellationToken);

        await Assert.That((await PlaceOrderHarness.StoredAsync(cancellationToken)).Select(order => order.Id))
            .IsEquivalentTo([first.Value, second.Value]);
    }
}
