using Microsoft.Extensions.Logging;

namespace ModularMonolith.SharedKernel.Api.ErrorHandling;

/// <summary>Source-generated log messages for <see cref="UnhandledExceptionHandler"/>.</summary>
internal static partial class UnhandledExceptionHandlerLogMessages
{
    [LoggerMessage(EventId = 1300, Level = LogLevel.Error, Message = "A request failed with an unhandled exception")]
    public static partial void UnhandledException(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 1301, Level = LogLevel.Information, Message = "The server refused to read a request and answered {StatusCode}")]
    public static partial void RequestRefused(ILogger logger, int statusCode);
}
