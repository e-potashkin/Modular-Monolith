using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.Modules.Orders.Domain.Events;

/// <summary>Raised when an order is placed. It carries the order's lines so a later consumer need not re-query.</summary>
/// <param name="OrderId">The identifier of the placed order.</param>
/// <param name="OccurredOn">When the order was placed.</param>
/// <param name="Lines">The lines the order carries.</param>
public sealed record OrderPlaced(Guid OrderId, DateTimeOffset OccurredOn, IReadOnlyCollection<OrderLine> Lines)
    : DomainEvent(OccurredOn);
