using Microsoft.Extensions.Configuration;

namespace ModularMonolith.SharedKernel.Application.Configuration;

/// <summary>Reads flags from the <c>FeatureFlags</c> configuration section.</summary>
/// <remarks>
/// A flag is off unless configuration says otherwise, so forgetting to add one keeps the feature
/// dark rather than switching it on by accident. A deployment that needs flags it can change
/// without a restart replaces this implementation; nothing else changes.
/// </remarks>
/// <param name="configuration">Holds the <c>FeatureFlags</c> section.</param>
public sealed class ConfigurationFeatureFlags(IConfiguration configuration) : IFeatureFlags
{
    /// <summary>The configuration section the flags are read from.</summary>
    public const string SectionName = "FeatureFlags";

    /// <inheritdoc />
    public Task<bool> IsEnabledAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var value = configuration[$"{SectionName}:{name}"];

        return Task.FromResult(bool.TryParse(value, out var enabled) && enabled);
    }
}
