using ModularMonolith.SharedKernel.Application.Messaging;

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Accumulates the outcome of domain event dispatch for one scope. The dispatcher never throws a
/// handler failure; the caller of the save reads it through <see cref="IDomainEventDispatchResult"/>.
/// Registered scoped, under both this type and that interface, as one instance.
/// </summary>
public sealed class DomainEventDispatchResult : IDomainEventDispatchResult
{
    private readonly List<DomainEventHandlerFailure> _failures = [];

    /// <inheritdoc />
    public int Succeeded { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<DomainEventHandlerFailure> Failures => _failures;

    internal void RecordSuccess() => Succeeded++;

    internal void RecordFailure(Type handlerType, Exception exception) =>
        _failures.Add(new DomainEventHandlerFailure(handlerType, exception));
}
