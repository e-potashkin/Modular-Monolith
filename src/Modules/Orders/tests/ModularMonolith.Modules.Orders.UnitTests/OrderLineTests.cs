using ErrorOr;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;

namespace ModularMonolith.Modules.Orders.UnitTests;

/// <summary>The value object on its own: a line that exists holds a price an order can carry.</summary>
public sealed class OrderLineTests
{
    private static readonly Guid Product = Guid.Parse("11111111-aaaa-4aaa-8aaa-000000000001");
    private static readonly Quantity Two = Quantity.Create(2).Value;

    [Test]
    public async Task A_line_holds_its_product_its_quantity_and_its_price()
    {
        var line = OrderLine.Create(Product, Two, 19.99m).Value;

        await Assert.That(line.ProductId).IsEqualTo(Product);
        await Assert.That(line.Quantity).IsEqualTo(Two);
        await Assert.That(line.Price).IsEqualTo(19.99m);
    }

    [Test]
    public async Task A_free_product_has_a_line() =>
        await Assert.That(OrderLine.Create(Product, Two, 0m).IsError).IsFalse();

    /// <summary>The Catalog gives the price, so the caller is not told that its request is wrong.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_negative_price_cannot_be_built_and_is_not_the_callers_mistake()
    {
        var line = OrderLine.Create(Product, Two, -0.01m);

        await Assert.That(line.Errors).IsEquivalentTo([OrderErrors.LinePriceNegative]);
        await Assert.That(line.FirstError.Type).IsEqualTo(ErrorType.Failure);
    }

    [Test]
    public async Task Two_lines_with_the_same_content_are_equal() =>
        await Assert.That(OrderLine.Create(Product, Two, 5m).Value).IsEqualTo(OrderLine.Create(Product, Two, 5m).Value);
}
