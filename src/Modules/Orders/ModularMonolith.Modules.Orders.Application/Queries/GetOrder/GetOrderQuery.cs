using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.Modules.Orders.Application.Queries.GetOrder;

/// <summary>Reads one order back by its identifier. It changes nothing and takes no validator.</summary>
/// <param name="OrderId">The identifier of the order to read.</param>
public sealed record GetOrderQuery(Guid OrderId) : IQuery<OrderDetails>;
