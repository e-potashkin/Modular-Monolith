namespace ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;

/// <summary>Asks the module to place a new order. The placement moment is the system's, never the caller's.</summary>
/// <param name="Lines">The lines the order carries: between 1 and 100, at most one per product.</param>
public sealed record PlaceOrderCommand(IReadOnlyCollection<PlaceOrderLine> Lines) : ICommand<Guid>;
