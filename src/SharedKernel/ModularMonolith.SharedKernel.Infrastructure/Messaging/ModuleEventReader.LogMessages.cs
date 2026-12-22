using Microsoft.Extensions.Logging;

namespace ModularMonolith.SharedKernel.Infrastructure.Messaging;

/// <summary>Source-generated log messages for <see cref="ModuleEventReader"/>.</summary>
internal static partial class ModuleEventReaderLogMessages
{
    [LoggerMessage(
        EventId = 1200,
        Level = LogLevel.Error,
        Message = "Reaction to {EventType} failed in {HandlerType} with {ExceptionType}; it is not retried")]
    public static partial void ReactionFailed(
        ILogger logger,
        string eventType,
        string handlerType,
        string exceptionType);
}
