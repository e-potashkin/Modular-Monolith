using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Events;

namespace ModularMonolith.Modules.Orders.UnitTests;

/// <summary>The order's factory on its own: what placement records, and that it checks nothing.</summary>
public sealed class OrderTests
{
    private static readonly DateTimeOffset PlacedOn = new(2026, 12, 22, 10, 15, 0, TimeSpan.Zero);

    [Test]
    public async Task Placing_records_an_open_order_with_its_priced_lines_and_the_moment()
    {
        var lines = new[] { new OrderLine(Guid.CreateVersion7(), 2, 19.99m), new OrderLine(Guid.CreateVersion7(), 5, 0m) };

        var order = Order.Place(lines, PlacedOn);

        await Assert.That(order.Id.Version).IsEqualTo(7);
        await Assert.That(order.Status).IsEqualTo(OrderStatus.Placed);
        await Assert.That(order.PlacedOn).IsEqualTo(PlacedOn);
        await Assert.That(order.Lines.SequenceEqual(lines)).IsTrue();
    }

    [Test]
    public async Task Placing_raises_one_event_with_the_identifier_the_moment_and_the_lines()
    {
        var lines = new[] { new OrderLine(Guid.CreateVersion7(), 3, 19.99m) };

        var order = Order.Place(lines, PlacedOn);

        var placed = (OrderPlaced)order.DomainEvents.Single();
        await Assert.That(placed.OrderId).IsEqualTo(order.Id);
        await Assert.That(placed.OccurredOn).IsEqualTo(PlacedOn);
        await Assert.That(placed.Lines.SequenceEqual(lines)).IsTrue();
    }

    [Test]
    public async Task The_factory_checks_nothing_because_the_validator_already_did() =>
        await Assert.That(Order.Place([], PlacedOn).Lines).IsEmpty();
}
