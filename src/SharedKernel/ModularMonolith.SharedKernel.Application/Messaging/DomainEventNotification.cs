using MediatR;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.SharedKernel.Application.Messaging;

/// <summary>
/// Adapts a domain event to the mediator's notification contract, so the domain layer never
/// references the mediator library. Replacing that library changes this file and nothing else.
/// </summary>
/// <typeparam name="TDomainEvent">The domain event carried.</typeparam>
/// <param name="DomainEvent">The event raised by an aggregate.</param>
public sealed record DomainEventNotification<TDomainEvent>(TDomainEvent DomainEvent) : INotification
    where TDomainEvent : IDomainEvent;

/// <summary>Handles a domain event raised inside the same module.</summary>
/// <typeparam name="TDomainEvent">The domain event handled.</typeparam>
public interface IDomainEventHandler<TDomainEvent> : INotificationHandler<DomainEventNotification<TDomainEvent>>
    where TDomainEvent : IDomainEvent;
