using ModularMonolith.Modules.ModuleName.Application.Commands.PlaceEntityName;

namespace ModularMonolith.Modules.ModuleName.UnitTests;

public sealed class PlaceEntityNameCommandValidatorTests
{
    private static readonly DateTimeOffset PlacedOn = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Rejects_a_blank_reference(string reference)
    {
        var result = new PlaceEntityNameCommandValidator().Validate(new PlaceEntityNameCommand(reference, PlacedOn));

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task Rejects_a_reference_longer_than_64_characters()
    {
        var result = new PlaceEntityNameCommandValidator()
            .Validate(new PlaceEntityNameCommand(new string('x', 65), PlacedOn));

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    [Arguments(1)]
    [Arguments(64)]
    public async Task Accepts_a_reference_of_valid_length(int length)
    {
        var result = new PlaceEntityNameCommandValidator()
            .Validate(new PlaceEntityNameCommand(new string('x', length), PlacedOn));

        await Assert.That(result.IsValid).IsTrue();
    }
}
