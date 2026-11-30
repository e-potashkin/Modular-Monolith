using Microsoft.Extensions.Logging;

namespace ModularMonolith.Modules.Orders.Application.Commands.CancelOrder;

/// <summary>
/// Warnings for the cancel handler. They carry the order identifier and the error code only.
/// </summary>
internal static partial class CancelOrderCommandHandlerLogMessages
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Cancel refused for order {OrderId} with {ErrorCode}.")]
    internal static partial void CancelRefused(ILogger logger, Guid orderId, string errorCode);
}
