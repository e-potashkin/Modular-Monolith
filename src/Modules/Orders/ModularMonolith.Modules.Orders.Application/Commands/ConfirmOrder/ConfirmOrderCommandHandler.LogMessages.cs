namespace ModularMonolith.Modules.Orders.Application.Commands.ConfirmOrder;

/// <summary>
/// Warnings for the confirm handler. They carry the order identifier and the error code only.
/// Not every one is a refusal: a follow-up that failed after the commit is logged here too, and
/// that move was applied. The error code is what says which happened.
/// </summary>
internal static partial class ConfirmOrderCommandHandlerLogMessages
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Confirm for order {OrderId} answered {ErrorCode}.")]
    internal static partial void ConfirmRefused(ILogger logger, Guid orderId, string errorCode);
}
