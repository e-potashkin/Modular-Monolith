namespace ModularMonolith.Modules.Orders.Application.Commands.CancelOrder;

/// <summary>
/// Warnings for the cancel handler. They carry the order identifier and the error code only.
/// Not every one is a refusal: a follow-up that failed after the commit is logged here too, and
/// that move was applied. The error code is what says which happened.
/// </summary>
internal static partial class CancelOrderCommandHandlerLogMessages
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Cancel for order {OrderId} answered {ErrorCode}.")]
    internal static partial void CancelRefused(ILogger logger, Guid orderId, string errorCode);
}
