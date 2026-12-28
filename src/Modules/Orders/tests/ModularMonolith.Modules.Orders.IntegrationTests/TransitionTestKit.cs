using ErrorOr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Application.Commands.CancelOrder;
using ModularMonolith.Modules.Orders.Application.Commands.ConfirmOrder;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Events;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// Helpers for the confirm and cancel tests: seeding an order in a given status without going
/// through the code under test, and sending a command as one request.
/// </summary>
internal static class TransitionTestKit
{
    public static readonly DateTimeOffset Earlier = new(2026, 11, 20, 8, 0, 0, TimeSpan.Zero);

    public static readonly OrderLine[] SeedLines =
    [
        OrderLine.Create(Guid.Parse("44444444-dddd-4ddd-8ddd-000000000001"), Quantity.Create(8731).Value, FakeProductAvailabilityService.Price).Value,
        OrderLine.Create(Guid.Parse("44444444-dddd-4ddd-8ddd-000000000002"), Quantity.Create(4219).Value, FakeProductAvailabilityService.Price).Value,
    ];

    /// <summary>Stores an order in <paramref name="status"/>, written by a context of its own with the aggregate's own methods.</summary>
    public static Task<Guid> SeedAsync(OrderStatus status, CancellationToken cancellationToken) =>
        SeedAsync(status, SeedLines, cancellationToken);

    /// <summary>Stores an order in <paramref name="status"/> that carries <paramref name="lines"/>.</summary>
    public static async Task<Guid> SeedAsync(
        OrderStatus status,
        IReadOnlyCollection<OrderLine> lines,
        CancellationToken cancellationToken)
    {
        var order = Order.Place(lines, [], Earlier).Value;
        if (status == OrderStatus.Confirmed)
        {
            order.Confirm([], Earlier);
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

    /// <summary>Registers a handler for both transition events, driven by one probe.</summary>
    /// <param name="probe">Counts the deliveries and decides whether the handler throws.</param>
    /// <returns>The registration the harness applies.</returns>
    public static Action<IServiceCollection> WithTransitionHandler(TransitionProbe probe) => services =>
    {
        services.AddSingleton(probe);
        services.AddScoped<INotificationHandler<DomainEventNotification<OrderConfirmed>>, RecordingTransitionHandler<OrderConfirmed>>();
        services.AddScoped<INotificationHandler<DomainEventNotification<OrderCancelled>>, RecordingTransitionHandler<OrderCancelled>>();
    };
}

/// <summary>Counts the transition-event deliveries, and fails on demand after counting.</summary>
internal sealed class TransitionProbe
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
internal sealed class RecordingTransitionHandler<TEvent>(TransitionProbe probe)
    : INotificationHandler<DomainEventNotification<TEvent>>
    where TEvent : IDomainEvent
{
    public Task Handle(DomainEventNotification<TEvent> notification, CancellationToken cancellationToken)
    {
        probe.Record();
        return probe.Failing
            ? throw new InvalidOperationException($"The {typeof(TEvent).Name} handler failed on purpose.")
            : Task.CompletedTask;
    }
}
