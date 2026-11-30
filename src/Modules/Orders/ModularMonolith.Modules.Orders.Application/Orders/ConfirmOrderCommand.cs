using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.Modules.Orders.Application;

/// <summary>Confirms a placed order.</summary>
/// <param name="OrderId">The order to confirm.</param>
public sealed record ConfirmOrderCommand(Guid OrderId) : ICommand;
