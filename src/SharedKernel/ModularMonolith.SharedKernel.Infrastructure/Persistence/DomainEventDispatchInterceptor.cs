using System.Reflection;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Collects the domain events aggregates raised when a save starts and hands them to their
/// handlers once it has committed, in one pass. Handler failures are recorded on the scoped
/// <see cref="DomainEventDispatchResult"/> and never thrown.
/// </summary>
/// <param name="services">The scope's service provider, used to resolve handlers.</param>
/// <param name="result">The scoped accumulator of handler outcomes.</param>
public sealed class DomainEventDispatchInterceptor(IServiceProvider services, DomainEventDispatchResult result)
    : SaveChangesInterceptor
{
    private static readonly Type HandlerDefinition = typeof(INotificationHandler<>);

    // The interceptor is scoped, like the context it serves, so this is one save's state. Saving
    // replaces it; Saved and Failed both consume it, so a later save never sees a stale snapshot.
    private List<(AggregateRoot Aggregate, IDomainEvent[] Events)>? _snapshot;

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result1,
        CancellationToken cancellationToken = default)
    {
        Collect(eventData);
        return base.SavingChangesAsync(eventData, result1, cancellationToken);
    }

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always. A module saves through
    /// <see cref="Application.Persistence.IUnitOfWork.SaveChangesAsync"/>, which is asynchronous.</exception>
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result1) =>
        throw NoSynchronousSave();

    /// <inheritdoc />
    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result1,
        CancellationToken cancellationToken = default)
    {
        await DispatchAsync(eventData, cancellationToken).ConfigureAwait(false);
        return await base.SavedChangesAsync(eventData, result1, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always. A synchronous save is refused before it
    /// writes, so this hook is unreachable; it refuses too rather than dispatch nothing silently.</exception>
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result1) =>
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
    // synchronous save is refused before it writes anything. `IUnitOfWork` exposes only
    // `SaveChangesAsync`, so no path in this repository reaches it; one added later fails loudly
    // and names the method to call instead, rather than committing and dropping its events.
    private static NotSupportedException NoSynchronousSave() =>
        new("This context dispatches domain events, which is asynchronous. Call SaveChangesAsync.");

    private static async Task InvokeAsync(object handler, MethodInfo handle, object notification, CancellationToken ct)
    {
        try
        {
            await ((Task)handle.Invoke(handler, [notification, ct])!).ConfigureAwait(false);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw ex.InnerException;
        }
    }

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
        // event a handler raises stays on the aggregate for the next pass. Accepted failure mode: a
        // handler that fails loses its event from the aggregate, so a retry must re-raise it.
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

    private async Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        var notificationType = typeof(DomainEventNotification<>).MakeGenericType(domainEvent.GetType());
        var handlerType = HandlerDefinition.MakeGenericType(notificationType);

        object[] handlers;
        object notification;
        try
        {
            handlers = [.. services.GetServices(handlerType)!.Where(h => h is not null).Cast<object>()];
            notification = Activator.CreateInstance(notificationType, domainEvent)!;
        }
        catch (Exception ex)
        {
            result.RecordFailure(handlerType, ex);
            return;
        }

        var handle = handlerType.GetMethod(nameof(INotificationHandler<DomainEventNotification<IDomainEvent>>.Handle))!;

        foreach (var handler in handlers)
        {
            try
            {
                await InvokeAsync(handler, handle, notification, cancellationToken).ConfigureAwait(false);
                result.RecordSuccess();
            }
            catch (Exception ex)
            {
                result.RecordFailure(handler.GetType(), ex);
            }
        }
    }
}
