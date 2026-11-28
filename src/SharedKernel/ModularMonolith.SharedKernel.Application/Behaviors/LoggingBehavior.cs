using System.Diagnostics;
using ErrorOr;
using MediatR;
using Microsoft.Extensions.Logging;

namespace ModularMonolith.SharedKernel.Application.Behaviors;

/// <summary>
/// Logs the start and the end of every request, and the errors a handler returns. It sits outside
/// the validation behaviour, so a request rejected by validation is still logged as handled with
/// its errors.
/// </summary>
/// <typeparam name="TRequest">The request being handled.</typeparam>
/// <typeparam name="TResponse">The response, which carries errors rather than throwing.</typeparam>
/// <param name="logger">Receives the messages.</param>
public sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IBaseRequest
    where TResponse : IErrorOr
{
    /// <summary>Logs around the rest of the pipeline.</summary>
    /// <param name="request">The request being handled.</param>
    /// <param name="next">The next step in the pipeline.</param>
    /// <param name="cancellationToken">Observed while the handler runs.</param>
    /// <returns>Whatever the handler returned, unchanged.</returns>
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        var requestName = typeof(TRequest).Name;
        LoggingBehaviorLogMessages.LogHandlingRequest(logger, requestName);

        var timestamp = Stopwatch.GetTimestamp();
        var response = await next(cancellationToken).ConfigureAwait(false);
        var elapsed = (long)Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds;

        if (response.IsError && response.Errors is { Count: > 0 } errors)
        {
            // The code and type, never the description: a description can carry caller input.
            var summary = string.Join(", ", errors.Select(error => $"{error.Type}:{error.Code}"));
            LoggingBehaviorLogMessages.LogRequestFailure(logger, requestName, summary);
        }

        LoggingBehaviorLogMessages.LogHandledRequest(logger, requestName, elapsed);

        return response;
    }
}
