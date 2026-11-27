namespace ModularMonolith.SharedKernel.Domain.Abstractions;

/// <summary>Base record for domain events. Stamps the identifier and the time of occurrence.</summary>
/// <param name="OccurredOn">When the fact occurred, in UTC.</param>
public abstract record DomainEvent(DateTimeOffset OccurredOn) : IDomainEvent
{
    /// <inheritdoc />
    public Guid Id { get; } = Guid.CreateVersion7();
}
