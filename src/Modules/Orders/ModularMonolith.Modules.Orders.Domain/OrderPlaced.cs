// SAMPLE: delete this file when you build your own module.
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.Modules.Orders.Domain;

/// <summary>Raised when an aggregate is placed.</summary>
/// <param name="OrderId">The identifier of the placed aggregate.</param>
/// <param name="PlacedOn">When it was placed.</param>
public sealed record OrderPlaced(Guid OrderId, DateTimeOffset PlacedOn) : DomainEvent(PlacedOn);
