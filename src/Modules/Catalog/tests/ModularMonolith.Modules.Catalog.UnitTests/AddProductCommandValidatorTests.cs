using ModularMonolith.Modules.Catalog.Application.Commands.AddProduct;

namespace ModularMonolith.Modules.Catalog.UnitTests;

/// <summary>AC-02: each bound of a new product, on both sides.</summary>
public sealed class AddProductCommandValidatorTests
{
    [Test]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments(null)]
    public async Task A_blank_name_is_refused(string? name) =>
        await Assert.That(Messages(name!, 1m)).IsEquivalentTo(["Name: A product name is 1 to 200 characters."]);

    [Test]
    public async Task A_name_of_201_characters_is_refused_and_200_is_accepted()
    {
        await Assert.That(Messages(new string('x', 201), 1m)).IsEquivalentTo(["Name: A product name is 1 to 200 characters."]);
        await Assert.That(Messages(new string('x', 200), 1m)).IsEmpty();
    }

    /// <summary>PostgreSQL cannot store the character, so the validator is the last place to refuse it as a caller's mistake.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_name_with_a_nul_character_is_refused() =>
        await Assert.That(Messages("a\0b", 1m)).IsEquivalentTo(["Name: A product name must not contain a NUL character."]);

    [Test]
    public async Task A_negative_price_is_refused_and_zero_is_accepted()
    {
        await Assert.That(Messages("Product 0001", -0.01m)).IsEquivalentTo(["Price: A price must not be negative."]);
        await Assert.That(Messages("Product 0001", 0m)).IsEmpty();
    }

    private static string[] Messages(string name, decimal price) =>
        [
            .. new AddProductCommandValidator()
                .Validate(new AddProductCommand(name, price))
                .Errors.Select(failure => $"{failure.PropertyName}: {failure.ErrorMessage}")
        ];
}
