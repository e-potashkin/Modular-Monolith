using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;

/// <summary>Asks the module to place a new order. The placement moment is the system's, never the caller's.</summary>
/// <param name="Reference">The caller's reference. It must not be blank and holds at most 64 characters.</param>
/// <param name="Lines">The lines the order carries: between 1 and 100, at most one per product.</param>
public sealed record PlaceOrderCommand(string Reference, IReadOnlyCollection<OrderLine> Lines) : ICommand<Guid>;
