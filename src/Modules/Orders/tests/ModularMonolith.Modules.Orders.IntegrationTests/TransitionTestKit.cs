using ErrorOr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Application.Commands.CancelOrder;
using ModularMonolith.Modules.Orders.Application.Commands.ConfirmOrder;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Events;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Application.Persistence;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// Helpers for the confirm and cancel tests: seeding an order in a given status without going
/// through the code under test, sending a command as one request, and a unit-of-work decorator
/// that lets a rival commit between the handler's read and the handler's save.
/// </summary>
internal static class TransitionTestKit
{
    public const string SeedReference = "CALLER-REF-SENSITIVE-0042";

    public static readonly DateTimeOffset Earlier = new(2026, 11, 20, 8, 0, 0, TimeSpan.Zero);

    public static readonly OrderLine[] SeedLines =
    [
        new(Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001"), 8731),
        new(Guid.Parse("44444444-dddd-4ddd-8ddd-000000000002"), 4219),
    ];

    /// <summary>Stores an order in <paramref name="status"/>, written by a context of its own with the aggregate's own methods.</summary>
    public static async Task<Guid> SeedAsync(OrderStatus status, CancellationToken cancellationToken)
    {
        var order = Order.Place(SeedReference, SeedLines, Earlier).Value;
        if (status == OrderStatus.Confirmed)
        {
            order.Confirm(Earlier);
        }
        else if (status == OrderStatus.Cancelled)
        {
            order.Cancel(Earlier);
        }

        await using var writing = OrdersDatabase.NewContext();
        writing.Set<Order>().Add(order);
        await writing.SaveChangesAsync(cancellationToken);
        return order.Id;
    }

    public static async Task<OrderStatus> StoredStatusAsync(Guid orderId, CancellationToken cancellationToken)
    {
        await using var reading = OrdersDatabase.NewContext();
        return (await reading.Set<Order>().AsNoTracking().SingleAsync(order => order.Id == orderId, cancellationToken)).Status;
    }

    /// <summary>Whether the stored order carries the unfinished-follow-up mark, read afresh.</summary>
    /// <param name="orderId">The order to read.</param>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>What the row says, not what any tracker holds.</returns>
    public static async Task<bool> StoredFollowUpPendingAsync(Guid orderId, CancellationToken cancellationToken)
    {
        await using var reading = OrdersDatabase.NewContext();
        return (await reading.Set<Order>().AsNoTracking().SingleAsync(order => order.Id == orderId, cancellationToken)).FollowUpPending;
    }

    public static async Task<ErrorOr<Success>> SendAsync(
        PlaceOrderHarness harness,
        bool confirm,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        await using var scope = harness.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        return confirm
            ? await sender.Send(new ConfirmOrderCommand(orderId), cancellationToken)
            : await sender.Send(new CancelOrderCommand(orderId), cancellationToken);
    }

    /// <summary>Wraps the module's unit of work so a rival can commit just before the first save reaches the database.</summary>
    public static Action<IServiceCollection> WithRival(RivalCommit rival) => services =>
    {
        services.AddSingleton(rival);
        services.AddScoped<IUnitOfWork>(provider =>
            new RivalUnitOfWork(provider.GetRequiredService<Infrastructure.Persistence.OrdersDbContext>(), rival));
    };

    /// <summary>Registers a handler for both transition events, driven by one probe.</summary>
    /// <param name="probe">Counts the deliveries and decides whether the handler throws.</param>
    /// <returns>The registration the harness applies.</returns>
    public static Action<IServiceCollection> WithTransitionFollowUp(TransitionFollowUpProbe probe) => services =>
    {
        services.AddSingleton(probe);
        services.AddScoped<INotificationHandler<DomainEventNotification<OrderConfirmed>>, RecordingTransitionHandler<OrderConfirmed>>();
        services.AddScoped<INotificationHandler<DomainEventNotification<OrderCancelled>>, RecordingTransitionHandler<OrderCancelled>>();
    };

    /// <summary>The competing change and a count of the saves the handler attempted.</summary>
    internal sealed class RivalCommit(Guid orderId, bool rivalConfirms)
    {
        private int _ran;

        public int SaveAttempts { get; set; }

        public async Task RunOnceAsync(CancellationToken cancellationToken)
        {
            if (Interlocked.Exchange(ref _ran, 1) == 1)
            {
                return;
            }

            // A second context, a second connection: this is a real commit that moves xmin.
            await using var rival = OrdersDatabase.NewContext();
            var order = await rival.Set<Order>().SingleAsync(o => o.Id == orderId, cancellationToken);
            if (rivalConfirms)
            {
                order.Confirm(PlaceOrderHarness.Now);
            }
            else
            {
                order.Cancel(PlaceOrderHarness.Now);
            }

            await rival.SaveChangesAsync(cancellationToken);
        }
    }

    private sealed class RivalUnitOfWork(IUnitOfWork inner, RivalCommit rival) : IUnitOfWork
    {
        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            rival.SaveAttempts++;
            await rival.RunOnceAsync(cancellationToken);
            return await inner.SaveChangesAsync(cancellationToken);
        }
    }
}

/// <summary>Counts the transition-event deliveries, and fails on demand after counting.</summary>
internal sealed class TransitionFollowUpProbe
{
    private readonly Lock _gate = new();
    private int _deliveries;

    /// <summary>How many times a registered transition handler ran.</summary>
    public int Deliveries
    {
        get
        {
            lock (_gate)
            {
                return _deliveries;
            }
        }
    }

    /// <summary>When true the handler throws after counting the call.</summary>
    public bool Failing { get; set; }

    public void Record()
    {
        lock (_gate)
        {
            _deliveries++;
        }
    }
}

/// <summary>
/// Counts one transition event's deliveries on the shared probe, and fails on demand. One generic
/// handler rather than one per event: the two differed only in the event they closed over, which
/// is the shape a rule gets fixed in one copy of and missed in the other.
/// </summary>
/// <typeparam name="TEvent">The transition event this handler receives.</typeparam>
/// <param name="probe">Counts the deliveries and decides whether the handler throws.</param>
internal sealed class RecordingTransitionHandler<TEvent>(TransitionFollowUpProbe probe)
    : INotificationHandler<DomainEventNotification<TEvent>>
    where TEvent : IDomainEvent
{
    public Task Handle(DomainEventNotification<TEvent> notification, CancellationToken cancellationToken)
    {
        probe.Record();
        return probe.Failing
            ? throw new InvalidOperationException($"The {typeof(TEvent).Name} follow-up failed on purpose.")
            : Task.CompletedTask;
    }
}
