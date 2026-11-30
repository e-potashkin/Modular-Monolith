using ErrorOr;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.Events;

namespace ModularMonolith.Modules.Orders.UnitTests;

/// <summary>
/// The order aggregate on its own, with no database: what placement records, what it refuses and
/// what the placement event carries. A refused placement is an <see cref="ErrorOr{TValue}"/>
/// error, never an exception, because a business rule does not throw.
/// </summary>
public sealed class OrderTests
{
    private static readonly DateTimeOffset PlacedOn = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

    /// <summary>
    /// The aggregate is the last word on whether an order is well formed, not the validator. A
    /// handler is one caller; a domain-event handler, a future importer or a test is another, and
    /// each would otherwise be free to build an order the module says cannot exist. These three
    /// are invariants of an order rather than bounds on a request: an order is identified by its
    /// reference, that reference fits the column the module gives it, and a line is for at least
    /// one of something. The arbitrary request caps — 10,000 per line, 100 lines — stay in the
    /// validator, which is what spec §5 means by bounds that are not business rules.
    /// </summary>
    /// <param name="blank">A reference carrying nothing that identifies the order.</param>
    /// <returns>The running test.</returns>
    [Test]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Place_refuses_a_reference_that_identifies_nothing(string blank)
    {
        ErrorOr<Order> result = Order.Place(blank, [new OrderLine(Guid.CreateVersion7(), 1)], PlacedOn);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Code).IsEqualTo(OrderErrors.ReferenceRequired.Code);
    }

    [Test]
    public async Task Place_refuses_a_reference_longer_than_the_column_that_stores_it()
    {
        var tooLong = new string('x', Order.ReferenceMaxLength + 1);

        ErrorOr<Order> result = Order.Place(tooLong, [new OrderLine(Guid.CreateVersion7(), 1)], PlacedOn);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Code).IsEqualTo(OrderErrors.ReferenceTooLong.Code);
    }

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    public async Task Place_refuses_a_line_that_is_for_no_items(int quantity)
    {
        var product = Guid.CreateVersion7();

        ErrorOr<Order> result = Order.Place("REF-1", [new OrderLine(product, quantity)], PlacedOn);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Code).IsEqualTo(OrderErrors.QuantityNotPositive.Code);
        await Assert.That(result.FirstError.Description.Contains(product.ToString(), StringComparison.Ordinal)).IsTrue();
    }

    /// <summary>
    /// AC-03's refusal comes from the module's catalog like every other, so one code never carries
    /// two descriptions and `OrderErrorsTests` can see it. It was built at the call site with a
    /// code off the `Orders.*` shape, which is the review finding F27.
    /// </summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Place_refuses_an_order_with_no_lines_from_the_catalog()
    {
        ErrorOr<Order> result = Order.Place("REF-1", [], PlacedOn);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Code).IsEqualTo(OrderErrors.NoLines.Code);
        await Assert.That(result.FirstError.Code).StartsWith("Orders.");
    }

    [Test]
    public async Task Place_records_the_order_as_placed_with_its_lines_reference_and_moment()
    {
        var lines = new[] { new OrderLine(Guid.CreateVersion7(), 2), new OrderLine(Guid.CreateVersion7(), 5) };

        ErrorOr<Order> result = Order.Place("REF-000123", lines, PlacedOn);

        await Assert.That(result.IsError).IsFalse();
        var order = result.Value;
        await Assert.That(order.Status).IsEqualTo(OrderStatus.Placed);
        await Assert.That(order.Reference).IsEqualTo("REF-000123");
        await Assert.That(order.PlacedOn).IsEqualTo(PlacedOn);
        await Assert.That(order.Id.Version).IsEqualTo(7);
        await Assert.That(order.Lines.Count).IsEqualTo(2);
        await Assert.That(order.Lines.SequenceEqual(lines)).IsTrue();
        await Assert.That(order.FollowUpPending).IsFalse();
    }

    [Test]
    public async Task Place_raises_exactly_one_placed_event()
    {
        var order = Order.Place("REF-000123", [new OrderLine(Guid.CreateVersion7(), 1)], PlacedOn).Value;

        await Assert.That(order.DomainEvents.Count).IsEqualTo(1);
        await Assert.That(order.DomainEvents.Single()).IsTypeOf<OrderPlaced>();
    }

    [Test]
    public async Task Place_with_no_lines_is_refused_with_a_validation_error_and_raises_no_event()
    {
        ErrorOr<Order> result = Order.Place("REF-000123", [], PlacedOn);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Type).IsEqualTo(ErrorType.Validation);
    }

    [Test]
    public async Task Place_with_no_lines_does_not_throw()
    {
        Exception? thrown = null;
        try
        {
            _ = Order.Place("REF-000123", [], PlacedOn);
        }
        catch (Exception exception)
        {
            thrown = exception;
        }

        await Assert.That(thrown).IsNull();
    }

    [Test]
    public async Task The_placed_event_carries_the_identifier_the_moment_and_the_line_set()
    {
        var lines = new[] { new OrderLine(Guid.CreateVersion7(), 3), new OrderLine(Guid.CreateVersion7(), 4) };
        var order = Order.Place("REF-000123", lines, PlacedOn).Value;

        var placed = order.DomainEvents.OfType<OrderPlaced>().Single();

        await Assert.That(placed.OrderId).IsEqualTo(order.Id);
        await Assert.That(placed.OccurredOn).IsEqualTo(PlacedOn);
        await Assert.That(placed.Lines.SequenceEqual(lines)).IsTrue();
    }

    [Test]
    public async Task Product_identifiers_are_recorded_exactly_as_given_and_resolved_against_nothing()
    {
        // Not v7, not registered anywhere: the module neither validates nor looks them up.
        var unknown = Guid.Parse("00000000-0000-0000-0000-00000000dead");
        var order = Order.Place("REF-000123", [new OrderLine(unknown, 1)], PlacedOn).Value;

        await Assert.That(order.Lines.Single().ProductId).IsEqualTo(unknown);
        await Assert.That(order.Lines.Single().Quantity).IsEqualTo(1);
    }

    [Test]
    public async Task Order_lines_are_equal_when_their_content_is_equal()
    {
        var product = Guid.CreateVersion7();

        await Assert.That(new OrderLine(product, 2)).IsEqualTo(new OrderLine(product, 2));
        await Assert.That(new OrderLine(product, 2)).IsNotEqualTo(new OrderLine(product, 3));
        await Assert.That(new OrderLine(product, 2)).IsNotEqualTo(new OrderLine(Guid.CreateVersion7(), 2));
    }

    [Test]
    public async Task Follow_up_pending_moves_only_through_its_named_methods()
    {
        var order = Order.Place("REF-000123", [new OrderLine(Guid.CreateVersion7(), 1)], PlacedOn).Value;

        order.MarkFollowUpPending();
        await Assert.That(order.FollowUpPending).IsTrue();

        order.ClearFollowUpPending();
        await Assert.That(order.FollowUpPending).IsFalse();
    }

    [Test]
    public async Task Follow_up_pending_has_no_public_setter()
    {
        var setter = typeof(Order).GetProperty(nameof(Order.FollowUpPending))?.SetMethod;

        await Assert.That(setter is null || !setter.IsPublic).IsTrue();
    }

    /// <summary>
    /// AC-02b at the factory, not only at the validator. `.claude/rules/system-design.md` puts a
    /// construction guard in the factory, and without it the only thing refusing a repeated product
    /// is the order-lines composite key, which surfaces as a database error the handler then has to
    /// tell apart from a lost race.
    /// </summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Place_with_one_product_on_two_lines_is_refused_and_names_the_product()
    {
        var product = Guid.CreateVersion7();

        ErrorOr<Order> result = Order.Place(
            "REF-000123",
            [new OrderLine(product, 2), new OrderLine(product, 5)],
            PlacedOn);

        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Type).IsEqualTo(ErrorType.Validation);
        await Assert.That(result.FirstError.Description).Contains(product.ToString());
    }

    /// <summary>Two different products on two lines remain ordinary.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Place_with_two_different_products_is_allowed()
    {
        var result = Order.Place(
            "REF-000123",
            [new OrderLine(Guid.CreateVersion7(), 2), new OrderLine(Guid.CreateVersion7(), 5)],
            PlacedOn);

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(result.Value.Lines.Count).IsEqualTo(2);
    }
}
