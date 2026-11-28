using Microsoft.Extensions.Configuration;
using ModularMonolith.SharedKernel.Application.Configuration;

namespace ModularMonolith.SharedKernel.Tests.Configuration;

/// <summary>
/// A flag is off unless configuration says otherwise, so forgetting one keeps the feature dark
/// rather than switching it on by accident.
/// </summary>
public sealed class ConfigurationFeatureFlagsTests
{
    [Test]
    [Arguments("true", true)]
    [Arguments("True", true)]
    [Arguments("false", false)]
    [Arguments("yes", false)]
    [Arguments("1", false)]
    [Arguments("", false)]
    public async Task A_configured_value_is_read_and_anything_unparseable_is_off(string value, bool expected)
    {
        var flags = NewFlags(new Dictionary<string, string?>
        {
            [$"{ConfigurationFeatureFlags.SectionName}:Orders.Place"] = value,
        });

        await Assert.That(await flags.IsEnabledAsync("Orders.Place", CancellationToken.None)).IsEqualTo(expected);
    }

    [Test]
    public async Task A_flag_that_configuration_does_not_mention_is_off()
    {
        var flags = NewFlags([]);

        await Assert.That(await flags.IsEnabledAsync("Orders.Place", CancellationToken.None)).IsFalse();
    }

    [Test]
    public async Task A_flag_of_another_name_does_not_switch_this_one_on()
    {
        var flags = NewFlags(new Dictionary<string, string?>
        {
            [$"{ConfigurationFeatureFlags.SectionName}:Orders.Cancel"] = "true",
        });

        await Assert.That(await flags.IsEnabledAsync("Orders.Place", CancellationToken.None)).IsFalse();
    }

    private static ConfigurationFeatureFlags NewFlags(Dictionary<string, string?> values) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
}
