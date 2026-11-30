namespace ModularMonolith.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Accumulates the outcome of domain event dispatch for one scope. The dispatcher never throws a
/// handler failure; the caller of the save reads it from here. Registered scoped.
/// </summary>
public sealed class DomainEventDispatchResult
{
    private readonly List<DomainEventHandlerFailure> _failures = [];

    /// <summary>Gets the number of handler invocations that completed.</summary>
    public int Succeeded { get; private set; }

    /// <summary>Gets the handlers that failed, in the order they ran.</summary>
    public IReadOnlyList<DomainEventHandlerFailure> Failures => _failures;

    internal void RecordSuccess() => Succeeded++;

    internal void RecordFailure(Type handlerType, Exception exception) =>
        _failures.Add(new DomainEventHandlerFailure(handlerType, exception));
}
