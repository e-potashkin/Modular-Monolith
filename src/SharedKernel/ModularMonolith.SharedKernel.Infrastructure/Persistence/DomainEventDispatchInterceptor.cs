using System.Reflection;
using MediatR;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Collects the domain events aggregates raised when a save starts and hands them to their
/// handlers once it has committed, in one pass. The first handler that fails stops the pass and
/// fails the save with <see cref="DomainEventDispatchException"/>. The change stays stored.
/// </summary>
/// <param name="services">The scope's service provider, used to resolve handlers.</param>
/// <param name="logger">Records which handler failed for which event, by type name only.</param>
public sealed class DomainEventDispatchInterceptor(
    IServiceProvider services,
    ILogger<DomainEventDispatchInterceptor> logger)
    : SaveChangesInterceptor
{
    // The one closed-at-runtime step the dispatcher needs. Events are held as IDomainEvent while
    // MediatR wants DomainEventNotification<TConcreteEvent>, so the concrete type is only known
    // here. Closing one generic method of our own — rather than building the notification and
    // looking the handler's method up by name — keeps the notification, the handler list and the
    // Handle call statically typed, so a rename cannot leave a spelling that fails on first use.
    private static readonly MethodInfo PublishTypedDefinition = typeof(DomainEventDispatchInterceptor)
        .GetMethod(nameof(PublishTypedAsync), BindingFlags.Instance | BindingFlags.NonPublic)!;

    // The interceptor is scoped, like the context it serves, so this is one save's state. Saving
    // replaces it; Saved and Failed both consume it, so a later save never sees a stale snapshot.
    private List<(AggregateRoot Aggregate, IDomainEvent[] Events)>? _snapshot;

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Collect(eventData);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always. A module saves through
    /// <see cref="Application.Persistence.IBaseUnitOfWork.SaveChangesAsync"/>, which is asynchronous.</exception>
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result) =>
        throw NoSynchronousSave();

    /// <inheritdoc />
    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        // Not the request's token. The change is already stored and nothing delivers its events
        // again, so a caller that hangs up now must not take them with it.
        await DispatchAsync(eventData, CancellationToken.None).ConfigureAwait(false);
        return await base.SavedChangesAsync(eventData, result, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always. A synchronous save is refused before it
    /// writes, so this hook is unreachable; it refuses too rather than dispatch nothing silently.</exception>
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result) =>
        throw NoSynchronousSave();

    /// <inheritdoc />
    public override Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        _snapshot = null;
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    /// <inheritdoc />
    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        _snapshot = null;
        base.SaveChangesFailed(eventData);
    }

    // Dispatching from EF Core's synchronous save would mean blocking on asynchronous handlers,
    // which `.claude/rules/dotnet.md` forbids outright — deadlock and thread-pool starvation. The
    // alternative, saving synchronously and dispatching nothing, loses events with no signal. So a
    // synchronous save is refused before it writes anything. `IBaseUnitOfWork` exposes only
    // `SaveChangesAsync`, so no path in this repository reaches it; one added later fails loudly
    // and names the method to call instead, rather than committing and dropping its events.
    private static NotSupportedException NoSynchronousSave() =>
        new("This context dispatches domain events, which is asynchronous. Call SaveChangesAsync.");

    private void Collect(DbContextEventData eventData)
    {
        _snapshot = [];

        // The change tracker, not the modified rows: an aggregate with no column change still counts.
        foreach (var entry in eventData.Context!.ChangeTracker.Entries<AggregateRoot>())
        {
            if (entry.Entity.DomainEvents.Count > 0)
            {
                _snapshot.Add((entry.Entity, [.. entry.Entity.DomainEvents]));
            }
        }
    }

    private async Task DispatchAsync(SaveChangesCompletedEventData eventData, CancellationToken cancellationToken)
    {
        var snapshot = _snapshot;
        _snapshot = null;

        if (snapshot is null or { Count: 0 })
        {
            return;
        }

        // Decision 1, defer while a transaction is open: this hook fires when the save returns, not
        // when an enclosing transaction commits. Dispatching here would run handlers before the commit.
        // We leave the events on the aggregates, so the first save outside a transaction delivers
        // them. Accepted failure mode: if nothing saves again, they stay undelivered.
        if (eventData.Context?.Database.CurrentTransaction is not null)
        {
            return;
        }

        // Decision 2, clear before publish: a handler already sees the aggregate cleared, and an
        // event a handler raises stays on the aggregate for the next pass. Accepted failure mode: when
        // a handler fails, its event and every event behind it are gone and nothing delivers them.
        foreach (var (aggregate, _) in snapshot)
        {
            aggregate.ClearDomainEvents();
        }

        foreach (var (_, events) in snapshot)
        {
            foreach (var domainEvent in events)
            {
                await PublishAsync(domainEvent, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken) =>
        (Task)PublishTypedDefinition
            .MakeGenericMethod(domainEvent.GetType())
            .Invoke(this, [domainEvent, cancellationToken])!;

    // Reached only through PublishTypedDefinition, which closes TEvent over the event's concrete
    // type. A resolution failure is reported against the handler interface, because no handler
    // instance exists yet to name.
    private async Task PublishTypedAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken)
        where TEvent : IDomainEvent
    {
        INotificationHandler<DomainEventNotification<TEvent>>[] handlers;
        try
        {
            handlers = [.. services.GetServices<INotificationHandler<DomainEventNotification<TEvent>>>()];
        }
        catch (Exception exception)
        {
            throw Failed(typeof(TEvent), typeof(INotificationHandler<DomainEventNotification<TEvent>>), exception);
        }

        var notification = new DomainEventNotification<TEvent>(domainEvent);

        foreach (var handler in handlers)
        {
            try
            {
                await handler.Handle(notification, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                throw Failed(typeof(TEvent), handler.GetType(), exception);
            }
        }
    }

    private DomainEventDispatchException Failed(Type eventType, Type handlerType, Exception exception)
    {
        DomainEventDispatchInterceptorLogMessages.HandlerFailed(logger, eventType.Name, handlerType.Name);
        return new DomainEventDispatchException(eventType, handlerType, exception);
    }
}
