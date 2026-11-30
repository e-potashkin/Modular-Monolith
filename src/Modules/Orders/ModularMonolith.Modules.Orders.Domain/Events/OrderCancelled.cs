using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.Modules.Orders.Domain.Events;

/// <summary>Raised when an order is cancelled.</summary>
/// <param name="OrderId">The identifier of the cancelled order.</param>
/// <param name="OccurredOn">When the order was cancelled.</param>
public sealed record OrderCancelled(Guid OrderId, DateTimeOffset OccurredOn)
    : DomainEvent(OccurredOn);
