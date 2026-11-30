using Microsoft.Extensions.Logging;

namespace ModularMonolith.Modules.Orders.Application.Commands.ConfirmOrder;

/// <summary>
/// Warnings for the confirm handler. They carry the order identifier and the error code only.
/// </summary>
internal static partial class ConfirmOrderCommandHandlerLogMessages
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Confirm refused for order {OrderId} with {ErrorCode}.")]
    internal static partial void ConfirmRefused(ILogger logger, Guid orderId, string errorCode);
}
