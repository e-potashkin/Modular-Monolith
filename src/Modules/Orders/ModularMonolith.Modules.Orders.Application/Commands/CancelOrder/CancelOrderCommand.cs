namespace ModularMonolith.Modules.Orders.Application.Commands.CancelOrder;

/// <summary>Cancels an open order. Confirmed and cancelled are final.</summary>
/// <param name="OrderId">The order to cancel.</param>
public sealed record CancelOrderCommand(Guid OrderId) : ICommand;
