// SAMPLE: delete this file when you build your own module.

namespace ModularMonolith.Modules.ModuleName.Domain.Events;

/// <summary>Raised when an aggregate is closed.</summary>
/// <param name="EntityNameId">The identifier of the closed aggregate.</param>
/// <param name="OccurredOn">When it was closed.</param>
public sealed record EntityNameClosed(Guid EntityNameId, DateTimeOffset OccurredOn) : DomainEvent(OccurredOn);
