namespace ModularMonolith.SharedKernel.Application.Configuration;

/// <summary>Answers whether a named feature is switched on.</summary>
/// <remarks>
/// The skeleton names no features of its own, so this takes the name rather than exposing one
/// method per feature: a module adds a flag without editing a shared interface.
/// </remarks>
public interface IFeatureFlags
{
    /// <summary>Tells whether a feature is enabled.</summary>
    /// <param name="name">The feature's name.</param>
    /// <param name="cancellationToken">Observed while the answer is fetched.</param>
    /// <returns><see langword="true"/> when the feature is on.</returns>
    Task<bool> IsEnabledAsync(string name, CancellationToken cancellationToken = default);
}
