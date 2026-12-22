namespace ModularMonolith.Modules.Orders.Application.Commands.ConfirmOrder;

/// <summary>
/// Warnings for the confirm handler. They carry the order identifier and the error code only.
/// </summary>
internal static partial class ConfirmOrderCommandHandlerLogMessages
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Confirm for order {OrderId} answered {ErrorCode}.")]
    internal static partial void ConfirmRefused(ILogger logger, Guid orderId, string errorCode);
}
