using Microsoft.Extensions.Logging;

namespace ModularMonolith.SharedKernel.Application.Behaviors;

/// <summary>
/// Source-generated log messages for <see cref="LoggingBehavior{TRequest,TResponse}"/>. They sit
/// in a sibling file rather than in a partial of the behaviour: the behaviour is an open generic,
/// and putting the generator on a partial of one duplicates the generated code per closed type.
/// A shared area class is for messages several types use; these belong to one.
/// </summary>
internal static partial class LoggingBehaviorLogMessages
{
    [LoggerMessage(EventId = 1000, Level = LogLevel.Information, Message = "Handling {RequestName}")]
    public static partial void LogHandlingRequest(ILogger logger, string requestName);

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Handled {RequestName} in {ElapsedMilliseconds} ms")]
    public static partial void LogHandledRequest(ILogger logger, string requestName, long elapsedMilliseconds);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Error, Message = "Request failure {RequestName}. Errors: {ErrorSummary}")]
    public static partial void LogRequestFailure(ILogger logger, string requestName, string errorSummary);
}
