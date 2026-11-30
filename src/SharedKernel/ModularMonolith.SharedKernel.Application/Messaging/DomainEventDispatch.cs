// SA1649 asks for one type per file named after it. These files deliberately group a few
// small, closely related contracts that are read together. The rule still applies
// everywhere else; remove this suppression if the group is ever split.
#pragma warning disable SA1649

namespace ModularMonolith.SharedKernel.Application.Messaging;

/// <summary>One domain event handler that threw after the unit of work had committed.</summary>
/// <param name="HandlerType">The concrete runtime type of the handler that failed.</param>
/// <param name="Exception">What the handler threw.</param>
public sealed record DomainEventHandlerFailure(Type HandlerType, Exception Exception);

/// <summary>
/// What the domain event handlers did after this scope's unit of work committed. The dispatcher
/// never throws a handler failure, so a handler that must answer for one reads it from here.
/// </summary>
/// <remarks>
/// This is the read side, in the application layer, so a module's handler learns the outcome
/// without referencing the infrastructure that produced it.
/// </remarks>
public interface IDomainEventDispatchResult
{
    /// <summary>Gets the number of handler invocations that completed.</summary>
    int Succeeded { get; }

    /// <summary>Gets the handlers that failed, in the order they ran.</summary>
    IReadOnlyList<DomainEventHandlerFailure> Failures { get; }
}
