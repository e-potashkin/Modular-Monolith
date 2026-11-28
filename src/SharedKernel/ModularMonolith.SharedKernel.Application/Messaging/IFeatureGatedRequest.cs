using ErrorOr;
using ModularMonolith.SharedKernel.Application.Configuration;

namespace ModularMonolith.SharedKernel.Application.Messaging;

/// <summary>
/// A command or query that runs only while a feature is on. The request declares its own check,
/// so the gate lives with the request rather than in a handler or a controller.
/// </summary>
/// <remarks>
/// <code>
/// public sealed record PlaceOrderCommand(string Reference) : ICommand&lt;Guid&gt;, IFeatureGatedRequest
/// {
///     public static Func&lt;IFeatureFlags, CancellationToken, Task&lt;Error?&gt;&gt; CheckFeatureEnabled { get; } =
///         async (flags, token) =&gt; await flags.IsEnabledAsync("Orders.Place", token)
///             ? null
///             : OrderErrors.PlacingDisabled;
/// }
/// </code>
/// </remarks>
public interface IFeatureGatedRequest
{
    /// <summary>
    /// Checks the features this request needs.
    /// </summary>
    /// <returns>
    /// <see langword="null"/> when every required feature is on; otherwise the error naming the
    /// one that is off.
    /// </returns>
    static abstract Func<IFeatureFlags, CancellationToken, Task<Error?>> CheckFeatureEnabled { get; }
}
