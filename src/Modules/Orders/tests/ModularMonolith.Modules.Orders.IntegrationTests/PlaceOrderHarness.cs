using ErrorOr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Orders.Application;
using ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Events;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;
using ModularMonolith.Modules.Orders.Infrastructure;
using ModularMonolith.SharedKernel.Application;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// The module wired as the host wires it — the shared application layer, the module's
/// registrations and the real dispatcher on a real PostgreSQL context — plus two test doubles: a
/// domain-event handler that records what it saw, and a log sink. Each placement runs in a scope
/// of its own, as each request does, so no tracker state leaks from one attempt into the next.
/// </summary>
internal sealed class PlaceOrderHarness : IAsyncDisposable
{
    public static readonly DateTimeOffset Now = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

    private readonly ServiceProvider _provider;

    private PlaceOrderHarness(ServiceProvider provider, PlacedProbe probe, LogCapture logs, FakeProductAvailabilityService catalog)
    {
        _provider = provider;
        Probe = probe;
        Logs = logs;
        Catalog = catalog;
    }

    public PlacedProbe Probe { get; }

    public LogCapture Logs { get; }

    public FakeProductAvailabilityService Catalog { get; }

    public static PlaceOrderHarness Create(Action<IServiceCollection>? configure = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{ModuleDataAccess.ConnectionName}"] = OrdersDatabase.ConnectionString,
            })
            .Build();

        var probe = new PlacedProbe();
        var logs = new LogCapture();
        var catalog = new FakeProductAvailabilityService();

        var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton(probe)
            .AddSingleton<IProductAvailabilityService>(catalog)
            .AddSingleton<TimeProvider>(new FixedTimeProvider(Now))
            .AddLogging(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(logs))
            .AddSharedApplication(typeof(PlaceOrderCommand).Assembly)
            .AddApplication()
            .AddInfrastructure(migrationOrder: 1)
            .AddScoped<INotificationHandler<DomainEventNotification<OrderPlaced>>, RecordingOrderPlacedHandler>();

        configure?.Invoke(services);

        return new PlaceOrderHarness(services.BuildServiceProvider(), probe, logs, catalog);
    }

    /// <summary>Every order stored, read through a context of its own so no tracker can serve it.</summary>
    public static async Task<List<Order>> StoredAsync(CancellationToken cancellationToken)
    {
        await using var reading = OrdersDatabase.NewContext();
        return await reading.Set<Order>().AsNoTracking().ToListAsync(cancellationToken);
    }

    /// <summary>
    /// One placement as one request: its own scope, through the mediator pipeline. The command
    /// carries no price; the lines name the one the Catalog answers, so a test can compare them.
    /// </summary>
    public async Task<ErrorOr<Guid>> PlaceAsync(
        IReadOnlyCollection<OrderLine> lines,
        CancellationToken cancellationToken)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new PlaceOrderCommand([.. lines.Select(line => new PlaceOrderLine(line.ProductId, line.Quantity.Value))]), cancellationToken);
    }

    public AsyncServiceScope CreateScope() => _provider.CreateAsyncScope();

    public ValueTask DisposeAsync() => _provider.DisposeAsync();

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

/// <summary>What the registered <see cref="OrderPlaced"/> handler saw, and whether it should fail.</summary>
internal sealed class PlacedProbe
{
    private readonly List<Call> _calls = [];

    public IReadOnlyList<Call> Calls => _calls;

    /// <summary>When true the handler throws after recording the call.</summary>
    public bool Failing { get; set; }

    public void Record(Call call) => _calls.Add(call);

    /// <summary>One handler invocation.</summary>
    /// <param name="OrderId">The order the event named.</param>
    /// <param name="LineCount">How many lines the event carried.</param>
    /// <param name="RowCommittedAndVisible">Whether a separate connection could see the order row when the handler ran.</param>
    internal sealed record Call(Guid OrderId, int LineCount, bool RowCommittedAndVisible);
}

internal sealed class RecordingOrderPlacedHandler(PlacedProbe probe)
    : INotificationHandler<DomainEventNotification<OrderPlaced>>
{
    public async Task Handle(DomainEventNotification<OrderPlaced> notification, CancellationToken cancellationToken)
    {
        // A context on its own connection can only see a COMMITTED row. This is how the tests prove
        // the dispatcher ran after a real commit rather than merely after the save call returned.
        await using var other = OrdersDatabase.NewContext();
        var visible = await other.Set<Order>()
            .AsNoTracking()
            .AnyAsync(order => order.Id == notification.DomainEvent.OrderId, cancellationToken);

        probe.Record(new PlacedProbe.Call(
            notification.DomainEvent.OrderId,
            notification.DomainEvent.Lines.Count,
            visible));

        if (probe.Failing)
        {
            throw new InvalidOperationException("The handler failed on purpose.");
        }
    }
}

/// <summary>Collects every log entry so a test can look for what must not be in one.</summary>
internal sealed class LogCapture : ILoggerProvider
{
    private readonly List<Entry> _entries = [];

    public IReadOnlyList<Entry> Entries => _entries;

    /// <summary>Forgets what was logged so far, so a test can look at one step alone.</summary>
    public void Clear()
    {
        lock (_entries)
        {
            _entries.Clear();
        }
    }

    public ILogger CreateLogger(string categoryName) => new Sink(categoryName, _entries);

    public void Dispose()
    {
    }

    /// <summary>One entry. <paramref name="Everything"/> joins the message, every structured value and the exception.</summary>
    internal sealed record Entry(string Category, LogLevel Level, string Everything);

    private sealed class Sink(string category, List<Entry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var parts = new List<string> { formatter(state, exception) };
            if (state is IEnumerable<KeyValuePair<string, object?>> values)
            {
                parts.AddRange(values.Select(pair => $"{pair.Key}={pair.Value}"));
            }

            if (exception is not null)
            {
                parts.Add(exception.ToString());
            }

            lock (entries)
            {
                entries.Add(new Entry(category, logLevel, string.Join(" | ", parts)));
            }
        }
    }
}
