namespace ModularMonolith.SharedKernel.Domain.Abstractions;

/// <summary>
/// A fact that happened inside a module, raised by an aggregate and handled in-process.
/// The domain layer deliberately knows nothing about the dispatcher: the application layer wraps
/// these for its mediator, so swapping that library never reaches the domain.
/// </summary>
public interface IDomainEvent
{
    /// <summary>Identifies this occurrence.</summary>
    Guid Id { get; }

    /// <summary>When the fact occurred, in UTC.</summary>
    DateTimeOffset OccurredOn { get; }
}
