using ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;

namespace ModularMonolith.Modules.ModuleName.UnitTests;

public sealed class PlaceEntityNameCommandValidatorTests
{
    private static readonly DateTimeOffset PlacedOn = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Rejects_a_blank_name(string name)
    {
        var result = new PlaceEntityNameCommandValidator().Validate(new PlaceEntityNameCommand(name, PlacedOn));

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task Rejects_a_name_longer_than_64_characters()
    {
        var result = new PlaceEntityNameCommandValidator()
            .Validate(new PlaceEntityNameCommand(new string('x', 65), PlacedOn));

        await Assert.That(result.IsValid).IsFalse();
    }

    /// <summary>PostgreSQL cannot store the character, so the validator is the last place to refuse it as a caller's mistake.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Rejects_a_name_with_a_nul_character()
    {
        var result = new PlaceEntityNameCommandValidator().Validate(new PlaceEntityNameCommand("a\0b", PlacedOn));

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    [Arguments(1)]
    [Arguments(64)]
    public async Task Accepts_a_name_of_valid_length(int length)
    {
        var result = new PlaceEntityNameCommandValidator()
            .Validate(new PlaceEntityNameCommand(new string('x', length), PlacedOn));

        await Assert.That(result.IsValid).IsTrue();
    }
}
