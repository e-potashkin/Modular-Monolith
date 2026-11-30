using Microsoft.Extensions.Logging;

namespace ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;

/// <summary>
/// Warnings for the placement handler. They carry the order identifier and the error code only:
/// never the caller's reference, a product identifier or a quantity.
/// </summary>
internal static partial class PlaceOrderCommandHandlerLogMessages
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Placement refused for order {OrderId} with {ErrorCode}.")]
    internal static partial void PlacementRefused(ILogger logger, Guid orderId, string errorCode);
}
