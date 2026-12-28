using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;

namespace ModularMonolith.Modules.Orders.UnitTests;

/// <summary>The value object on its own: a quantity that exists is a quantity in range.</summary>
public sealed class QuantityTests
{
    [Test]
    [Arguments(1)]
    [Arguments(10000)]
    public async Task A_quantity_in_range_holds_its_number(int value)
    {
        var quantity = Quantity.Create(value);

        await Assert.That(quantity.IsError).IsFalse();
        await Assert.That(quantity.Value.Value).IsEqualTo(value);
    }

    [Test]
    [Arguments(int.MinValue)]
    [Arguments(-1)]
    [Arguments(0)]
    [Arguments(10001)]
    public async Task A_quantity_out_of_range_cannot_be_built(int value)
    {
        var quantity = Quantity.Create(value);

        await Assert.That(quantity.IsError).IsTrue();
        await Assert.That(quantity.FirstError).IsEqualTo(OrderErrors.QuantityOutOfRange);
    }

    [Test]
    public async Task Two_quantities_of_one_number_are_equal() =>
        await Assert.That(Quantity.Create(3).Value).IsEqualTo(Quantity.Create(3).Value);
}
