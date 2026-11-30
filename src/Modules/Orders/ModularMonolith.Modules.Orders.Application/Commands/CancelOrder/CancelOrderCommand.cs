using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.Modules.Orders.Application.Commands.CancelOrder;

/// <summary>Cancels an order that is not yet cancelled.</summary>
/// <param name="OrderId">The order to cancel.</param>
public sealed record CancelOrderCommand(Guid OrderId) : ICommand;
