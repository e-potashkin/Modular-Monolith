using Microsoft.Extensions.Logging;

namespace ModularMonolith.SharedKernel.Application.Behaviors;

/// <summary>
/// Source-generated log messages for <see cref="FeatureFlagBehavior{TRequest,TResponse}"/>, in a
/// sibling file because the behaviour is an open generic.
/// </summary>
internal static partial class FeatureFlagBehaviorLogMessages
{
    [LoggerMessage(EventId = 1100, Level = LogLevel.Warning, Message = "{RequestName} blocked: feature off ({ErrorCode})")]
    public static partial void LogFeatureBlocked(ILogger logger, string requestName, string errorCode);
}
