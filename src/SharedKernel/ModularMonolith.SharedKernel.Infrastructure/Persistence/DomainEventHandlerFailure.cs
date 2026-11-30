namespace ModularMonolith.SharedKernel.Infrastructure.Persistence;

/// <summary>One domain event handler that threw after the unit of work had committed.</summary>
/// <param name="HandlerType">The concrete runtime type of the handler that failed.</param>
/// <param name="Exception">What the handler threw.</param>
public sealed record DomainEventHandlerFailure(Type HandlerType, Exception Exception);
