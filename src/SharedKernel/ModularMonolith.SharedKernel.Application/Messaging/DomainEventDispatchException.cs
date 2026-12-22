namespace ModularMonolith.SharedKernel.Application.Messaging;

/// <summary>
/// A domain-event handler failed after the unit of work had committed. The change is stored, the
/// handlers and events behind the failed one did not run, and nothing delivers the event again.
/// </summary>
/// <remarks>
/// No command handler catches this. It fails the request, and the shared exception handler answers
/// it with the fixed body. The message names types only, never the event's content.
/// </remarks>
/// <param name="eventType">The type of the event being delivered.</param>
/// <param name="handlerType">The type of the handler that failed.</param>
/// <param name="innerException">What the handler threw.</param>
public sealed class DomainEventDispatchException(Type eventType, Type handlerType, Exception innerException)
    : Exception($"The handler {handlerType.Name} failed for the domain event {eventType.Name}. The change is stored.", innerException)
{
    /// <summary>The type of the event being delivered.</summary>
    public Type EventType { get; } = eventType;

    /// <summary>The type of the handler that failed.</summary>
    public Type HandlerType { get; } = handlerType;
}
