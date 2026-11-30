// SAMPLE: delete this file when you build your own module.
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.Modules.ModuleName.Domain.Events;

/// <summary>Raised when an aggregate is placed.</summary>
/// <param name="EntityNameId">The identifier of the placed aggregate.</param>
/// <param name="PlacedOn">When it was placed.</param>
public sealed record EntityNamePlaced(Guid EntityNameId, DateTimeOffset PlacedOn) : DomainEvent(PlacedOn);
