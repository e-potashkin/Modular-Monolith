using ErrorOr;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.Events;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;

namespace ModularMonolith.Modules.Orders.UnitTests;

/// <summary>The order's factory on its own: what placement records, and what it refuses.</summary>
public sealed class OrderTests
{
    private static readonly DateTimeOffset PlacedOn = new(2026, 12, 22, 10, 15, 0, TimeSpan.Zero);

    [Test]
    public async Task Placing_records_an_open_order_with_its_priced_lines_and_the_moment()
    {
        var lines = new[] { OrderLine.Create(Guid.CreateVersion7(), Quantity.Create(2).Value, 19.99m).Value, OrderLine.Create(Guid.CreateVersion7(), Quantity.Create(5).Value, 0m).Value };

        var order = Order.Place(lines, [], PlacedOn).Value;

        await Assert.That(order.Id.Version).IsEqualTo(7);
        await Assert.That(order.Status).IsEqualTo(OrderStatus.Placed);
        await Assert.That(order.PlacedOn).IsEqualTo(PlacedOn);
        await Assert.That(order.Lines.SequenceEqual(lines)).IsTrue();
    }

    [Test]
    public async Task Placing_raises_one_event_with_the_identifier_the_moment_and_the_lines()
    {
        var lines = new[] { OrderLine.Create(Guid.CreateVersion7(), Quantity.Create(3).Value, 19.99m).Value };

        var order = Order.Place(lines, [], PlacedOn).Value;

        var placed = (OrderPlaced)order.DomainEvents.Single();
        await Assert.That(placed.OrderId).IsEqualTo(order.Id);
        await Assert.That(placed.OccurredOn).IsEqualTo(PlacedOn);
        await Assert.That(placed.Lines.SequenceEqual(lines)).IsTrue();
    }

    [Test]
    public async Task An_order_without_lines_is_refused() =>
        await Assert.That(Reasons([])).IsEquivalentTo([OrderErrors.NoLines]);

    [Test]
    public async Task An_order_carries_a_hundred_lines_and_not_one_more()
    {
        await Assert.That(Order.Place(Lines(100), [], PlacedOn).IsError).IsFalse();
        await Assert.That(Reasons(Lines(101))).IsEquivalentTo([OrderErrors.TooManyLines]);
    }

    [Test]
    public async Task Every_product_named_on_two_lines_is_a_reason_of_its_own()
    {
        var (first, second) = (Lines(1)[0], Lines(1)[0]);

        await Assert.That(Reasons([first, first, second, second, second, Lines(1)[0]])).IsEquivalentTo(
            [OrderErrors.ProductRepeated(first.ProductId), OrderErrors.ProductRepeated(second.ProductId)]);
    }

    [Test]
    public async Task Every_reason_is_reported_at_once()
    {
        var lines = Lines(100);

        await Assert.That(Reasons([.. lines, lines[0]])).IsEquivalentTo(
            [OrderErrors.TooManyLines, OrderErrors.ProductRepeated(lines[0].ProductId)]);
    }

    /// <summary>A refused product has no line, so counting the lines would add a reason that is not true.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_refused_product_is_the_only_reason_even_when_no_line_is_left()
    {
        RefusedProduct[] refused = [new(Guid.CreateVersion7(), RefusedProduct.NotHeld)];

        var result = Order.Place([], refused, PlacedOn);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.Errors.Select(error => error.Code)).IsEquivalentTo([OrderErrors.ProductsCannotBeOrdered.Code]);
        await Assert.That((IEnumerable<RefusedProduct>)result.FirstError.Metadata!["products"]).IsEquivalentTo(refused);
    }

    private static List<Error> Reasons(IReadOnlyCollection<OrderLine> lines) => Order.Place(lines, [], PlacedOn).ErrorsOrEmptyList;

    private static OrderLine[] Lines(int count) =>
        [.. Enumerable.Range(0, count).Select(_ => OrderLine.Create(Guid.CreateVersion7(), Quantity.Create(1).Value, 5m).Value)];
}
