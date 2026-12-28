// SAMPLE: delete this file when you build your own module.
using ModularMonolith.Modules.ModuleName.Domain.Errors;
using ModularMonolith.Modules.ModuleName.Domain.ValueObjects;

namespace ModularMonolith.Modules.ModuleName.UnitTests;

/// <summary>The value object on its own: a name that exists is a name the module accepts.</summary>
public sealed class EntityNameNameTests
{
    [Test]
    public async Task A_name_of_64_characters_is_the_longest_one()
    {
        await Assert.That(EntityNameName.Create(new string('x', 64)).Value.Value).IsEqualTo(new string('x', 64));
        await Assert.That(EntityNameName.Create(new string('x', 65)).Errors).IsEquivalentTo([EntityNameErrors.NameOutOfRange]);
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments(null)]
    public async Task A_blank_name_cannot_be_built(string? text) =>
        await Assert.That(EntityNameName.Create(text!).Errors).IsEquivalentTo([EntityNameErrors.NameOutOfRange]);

    [Test]
    public async Task Every_reason_is_reported_at_once() =>
        await Assert.That(EntityNameName.Create(new string('\0', 65)).Errors)
            .IsEquivalentTo([EntityNameErrors.NameOutOfRange, EntityNameErrors.NameHoldsNul]);

    [Test]
    public async Task Two_names_of_one_text_are_equal() =>
        await Assert.That(EntityNameName.Create("item-1").Value).IsEqualTo(EntityNameName.Create("item-1").Value);
}
