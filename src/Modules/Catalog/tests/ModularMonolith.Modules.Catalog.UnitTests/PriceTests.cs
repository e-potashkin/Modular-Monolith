using ModularMonolith.Modules.Catalog.Domain.Errors;
using ModularMonolith.Modules.Catalog.Domain.ValueObjects;

namespace ModularMonolith.Modules.Catalog.UnitTests;

/// <summary>The value object on its own: a price that exists is not negative.</summary>
public sealed class PriceTests
{
    [Test]
    public async Task A_price_of_zero_or_more_holds_its_amount()
    {
        await Assert.That(Price.Create(0m).Value.Value).IsEqualTo(0m);
        await Assert.That(Price.Create(19.990001m).Value.Value).IsEqualTo(19.990001m);
    }

    [Test]
    public async Task A_negative_price_cannot_be_built() =>
        await Assert.That(Price.Create(-0.01m).Errors).IsEquivalentTo([ProductErrors.ProductPriceNegative]);

    [Test]
    public async Task Two_prices_of_one_amount_are_equal() =>
        await Assert.That(Price.Create(5m).Value).IsEqualTo(Price.Create(5.00m).Value);
}
