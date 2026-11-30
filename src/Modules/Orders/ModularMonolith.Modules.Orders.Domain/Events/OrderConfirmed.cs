using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.Modules.Orders.Domain.Events;

/// <summary>Raised when an order is confirmed.</summary>
/// <param name="OrderId">The identifier of the confirmed order.</param>
/// <param name="OccurredOn">When the order was confirmed.</param>
public sealed record OrderConfirmed(Guid OrderId, DateTimeOffset OccurredOn)
    : DomainEvent(OccurredOn);
