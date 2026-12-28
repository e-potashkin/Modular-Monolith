using ModularMonolith.Modules.Catalog.Domain.Errors;
using ModularMonolith.Modules.Catalog.Domain.ValueObjects;

namespace ModularMonolith.Modules.Catalog.UnitTests;

/// <summary>The value object on its own: a name that exists is a name the module accepts.</summary>
public sealed class ProductNameTests
{
    [Test]
    [Arguments("Product 0001", "Product 0001")]
    [Arguments("  Product 0001 ", "Product 0001")]
    public async Task A_name_holds_its_text_without_the_spaces_around_it(string text, string held) =>
        await Assert.That(ProductName.Create(text).Value.Value).IsEqualTo(held);

    [Test]
    public async Task A_name_of_200_characters_is_the_longest_one()
    {
        await Assert.That(ProductName.Create(new string('x', 200)).IsError).IsFalse();
        await Assert.That(ProductName.Create(new string('x', 201)).Errors).IsEquivalentTo([ProductErrors.ProductNameOutOfRange]);
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments(null)]
    public async Task A_blank_name_cannot_be_built(string? text) =>
        await Assert.That(ProductName.Create(text!).Errors).IsEquivalentTo([ProductErrors.ProductNameOutOfRange]);

    [Test]
    public async Task Every_reason_is_reported_at_once() =>
        await Assert.That(ProductName.Create(new string('\0', 201)).Errors)
            .IsEquivalentTo([ProductErrors.ProductNameOutOfRange, ProductErrors.ProductNameHoldsNul]);

    [Test]
    public async Task Two_names_of_one_text_are_equal() =>
        await Assert.That(ProductName.Create("Product 0001").Value).IsEqualTo(ProductName.Create(" Product 0001").Value);
}
