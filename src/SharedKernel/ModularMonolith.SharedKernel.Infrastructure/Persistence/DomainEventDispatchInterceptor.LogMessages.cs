using Microsoft.Extensions.Logging;

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence;

/// <summary>Source-generated log messages for <see cref="DomainEventDispatchInterceptor"/>.</summary>
internal static partial class DomainEventDispatchInterceptorLogMessages
{
    [LoggerMessage(
        EventId = 1210,
        Level = LogLevel.Error,
        Message = "Domain event {EventType} failed in {HandlerType}; the change is stored and the event is not delivered again")]
    public static partial void HandlerFailed(ILogger logger, string eventType, string handlerType);
}
