using ModularMonolith.Modules.Orders.Domain.Entities;

namespace ModularMonolith.Modules.Orders.Application.Queries.GetOrder;

/// <summary>One order as a query returns it: the facts a caller needs and nothing more.</summary>
/// <param name="Id">The order's identifier.</param>
/// <param name="Status">Where the order stands in its lifecycle.</param>
/// <param name="PlacedOn">The moment the system placed the order.</param>
/// <param name="Lines">The order's lines.</param>
public sealed record OrderDetails(
    Guid Id,
    OrderStatus Status,
    DateTimeOffset PlacedOn,
    IReadOnlyCollection<OrderLineDetails> Lines);
