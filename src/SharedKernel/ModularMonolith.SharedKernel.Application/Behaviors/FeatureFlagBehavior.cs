using ErrorOr;
using MediatR;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Application.Configuration;
using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.SharedKernel.Application.Behaviors;

/// <summary>
/// Stops a request whose feature is switched off, before the handler runs. It applies only to a
/// request that declares a gate, so an ordinary request pays nothing for this.
/// </summary>
/// <typeparam name="TRequest">The gated request.</typeparam>
/// <typeparam name="TResponse">The response, which carries errors rather than throwing.</typeparam>
/// <param name="logger">Records what was blocked.</param>
/// <param name="featureFlags">Answers whether the feature is on.</param>
public sealed class FeatureFlagBehavior<TRequest, TResponse>(
    ILogger<FeatureFlagBehavior<TRequest, TResponse>> logger,
    IFeatureFlags featureFlags)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IFeatureGatedRequest
    where TResponse : IErrorOr
{
    /// <summary>Runs the gate, then the rest of the pipeline.</summary>
    /// <param name="request">The request being handled.</param>
    /// <param name="next">The next step in the pipeline.</param>
    /// <param name="cancellationToken">Observed while the check and the handler run.</param>
    /// <returns>The handler's response, or the error naming the feature that is off.</returns>
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        var error = await TRequest.CheckFeatureEnabled(featureFlags, cancellationToken).ConfigureAwait(false);

        if (error is null)
        {
            return await next(cancellationToken).ConfigureAwait(false);
        }

        FeatureFlagBehaviorLogMessages.LogFeatureBlocked(logger, typeof(TRequest).Name, error.Value.Code);

        // ErrorOr<T> converts from Error implicitly, but TResponse is only known to be IErrorOr,
        // so the conversion cannot be bound at compile time. The cast picks it up at run time.
        return (TResponse)(dynamic)error.Value;
    }
}
