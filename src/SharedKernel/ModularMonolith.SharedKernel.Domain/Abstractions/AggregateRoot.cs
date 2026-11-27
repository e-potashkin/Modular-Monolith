namespace ModularMonolith.SharedKernel.Domain.Abstractions;

/// <summary>
/// The entry point to a consistency boundary. Only an aggregate root is loaded and saved as a
/// whole, and only it raises domain events.
/// </summary>
public abstract class AggregateRoot : Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    /// <inheritdoc />
    protected AggregateRoot()
    {
    }

    /// <inheritdoc />
    protected AggregateRoot(Guid id)
        : base(id)
    {
    }

    /// <summary>Events raised since the aggregate was loaded, in the order they were raised.</summary>
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    /// <summary>Forgets the raised events. The unit of work calls this once it has dispatched them.</summary>
    public void ClearDomainEvents() => _domainEvents.Clear();

    /// <summary>Records that something happened inside this aggregate.</summary>
    /// <param name="domainEvent">The fact to record.</param>
    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
}
