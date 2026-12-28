using System.Data.Common;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModularMonolith.Modules.Catalog.Contracts;
using ModularMonolith.Modules.Orders.Application.Events;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Infrastructure;
using ModularMonolith.SharedKernel.Infrastructure.Messaging;
using ModularMonolith.SharedKernel.TestUtilities;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// The Orders module's reaction to a discontinued product, through the real event bus and its
/// hosted reader. The reaction runs outside the publisher's work, so each test polls for the
/// result for at most the five seconds the spec allows.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class ProductDiscontinuedReactionTests
{
    private static readonly Guid Product = Guid.CreateVersion7();

    private static readonly OrderLine[] WithProduct =
        [OrderLine.Create(Product, Quantity.Create(1).Value, FakeProductAvailabilityService.Price).Value, OrderLine.Create(Guid.CreateVersion7(), Quantity.Create(2).Value, FakeProductAvailabilityService.Price).Value];

    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    /// <summary>The two open orders that carry the product are cancelled, and nothing else changes.</summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Only_the_open_orders_that_carry_the_product_are_cancelled(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var probe = new TransitionProbe();
        await using var harness = PlaceOrderHarness.Create(OnTheBus + TransitionTestKit.WithTransitionHandler(probe));
        var first = await TransitionTestKit.SeedAsync(OrderStatus.Placed, WithProduct, cancellationToken);
        var second = await TransitionTestKit.SeedAsync(OrderStatus.Placed, WithProduct, cancellationToken);
        var confirmed = await TransitionTestKit.SeedAsync(OrderStatus.Confirmed, WithProduct, cancellationToken);
        var other = await TransitionTestKit.SeedAsync(OrderStatus.Placed, cancellationToken);

        await using var running = await RunningReader.StartAsync(harness, cancellationToken);
        await running.PublishAsync(new ProductDiscontinuedModuleEvent(Product), cancellationToken);

        // The events follow the commit, so two deliveries also mean both cancellations are stored.
        await EventuallyAsync(() => probe.Deliveries == 2, cancellationToken);
        await Assert.That(await TransitionTestKit.StoredStatusAsync(first, cancellationToken)).IsEqualTo(OrderStatus.Cancelled);
        await Assert.That(await TransitionTestKit.StoredStatusAsync(second, cancellationToken)).IsEqualTo(OrderStatus.Cancelled);
        await Assert.That(await TransitionTestKit.StoredStatusAsync(confirmed, cancellationToken)).IsEqualTo(OrderStatus.Confirmed);
        await Assert.That(await TransitionTestKit.StoredStatusAsync(other, cancellationToken)).IsEqualTo(OrderStatus.Placed);
    }

    [Test]
    public async Task A_second_delivery_finds_no_open_order_and_changes_nothing(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var probe = new TransitionProbe();
        await using var harness = PlaceOrderHarness.Create(OnTheBus + TransitionTestKit.WithTransitionHandler(probe));
        var order = await TransitionTestKit.SeedAsync(OrderStatus.Placed, WithProduct, cancellationToken);
        var last = Guid.CreateVersion7();
        await TransitionTestKit.SeedAsync(OrderStatus.Placed, [OrderLine.Create(last, Quantity.Create(1).Value, FakeProductAvailabilityService.Price).Value], cancellationToken);

        await using var running = await RunningReader.StartAsync(harness, cancellationToken);
        await running.PublishAsync(new ProductDiscontinuedModuleEvent(Product), cancellationToken);
        await running.PublishAsync(new ProductDiscontinuedModuleEvent(Product), cancellationToken);

        // One reader delivers in order, so the third event's reaction proves the second is done.
        await running.PublishAsync(new ProductDiscontinuedModuleEvent(last), cancellationToken);
        await EventuallyAsync(() => probe.Deliveries >= 2, cancellationToken);

        await Assert.That(probe.Deliveries).IsEqualTo(2);
        await Assert.That(await TransitionTestKit.StoredStatusAsync(order, cancellationToken)).IsEqualTo(OrderStatus.Cancelled);
        await Assert.That(Failures(harness)).IsEmpty();
    }

    /// <summary>A save that fails after its updates ran leaves every order open, and is logged once.</summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_save_that_fails_leaves_every_order_open_and_logs_type_names_only(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create(OnTheBus + FailingUpdate.Register());
        var first = await TransitionTestKit.SeedAsync(OrderStatus.Placed, WithProduct, cancellationToken);
        var second = await TransitionTestKit.SeedAsync(OrderStatus.Placed, WithProduct, cancellationToken);

        await using var running = await RunningReader.StartAsync(harness, cancellationToken);
        await running.PublishAsync(new ProductDiscontinuedModuleEvent(Product), cancellationToken);

        await EventuallyAsync(() => Failures(harness).Length > 0, cancellationToken);
        var failure = Failures(harness).Single();
        await Assert.That(failure).Contains(nameof(ProductDiscontinuedModuleEvent));
        await Assert.That(failure).Contains(nameof(ProductDiscontinuedModuleEventHandler));
        await Assert.That(failure).DoesNotContain(FailingUpdate.Message);
        await Assert.That(failure).DoesNotContain(Product.ToString());
        await Assert.That(await TransitionTestKit.StoredStatusAsync(first, cancellationToken)).IsEqualTo(OrderStatus.Placed);
        await Assert.That(await TransitionTestKit.StoredStatusAsync(second, cancellationToken)).IsEqualTo(OrderStatus.Placed);
    }

    [Test]
    public async Task Every_order_is_cancelled_by_one_read_and_one_save(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var probe = new TransitionProbe();
        var counter = new RoundTripCounter();
        await using var harness = PlaceOrderHarness.Create(
            OnTheBus + TransitionTestKit.WithTransitionHandler(probe) + CountingOptions<OrdersDbContext>.Register(counter));
        for (var index = 0; index < 5; index++)
        {
            await TransitionTestKit.SeedAsync(OrderStatus.Placed, WithProduct, cancellationToken);
        }

        counter.Reset();
        await using var running = await RunningReader.StartAsync(harness, cancellationToken);
        await running.PublishAsync(new ProductDiscontinuedModuleEvent(Product), cancellationToken);

        await EventuallyAsync(() => probe.Deliveries == 5, cancellationToken);
        await Assert.That(counter.RoundTrips).IsEqualTo(2);
    }

    private static Action<IServiceCollection> OnTheBus => services => services.AddInMemoryEventBus();

    /// <summary>What the reader logged at error level.</summary>
    private static string[] Failures(PlaceOrderHarness harness)
    {
        // The reader logs from its own thread, and the capture guards its list with itself.
        lock (harness.Logs.Entries)
        {
            return [
                .. harness.Logs.Entries
                    .Where(entry => entry.Level == LogLevel.Error && entry.Category == typeof(ModuleEventReader).FullName)
                    .Select(entry => entry.Everything)
            ];
        }
    }

    private static async Task EventuallyAsync(Func<bool> condition, CancellationToken cancellationToken)
    {
        var waited = Stopwatch.StartNew();
        while (!condition())
        {
            await Assert.That(waited.Elapsed).IsLessThan(TimeSpan.FromSeconds(5))
                .Because("the reaction must finish within five seconds");
            await Task.Delay(20, cancellationToken);
        }
    }

    /// <summary>The harness's hosted reader, running. The harness itself starts no hosted service.</summary>
    private sealed class RunningReader(IHostedService reader, IEventBus bus) : IAsyncDisposable
    {
        public static async Task<RunningReader> StartAsync(PlaceOrderHarness harness, CancellationToken cancellationToken)
        {
            await using var scope = harness.CreateScope();
            var reader = scope.ServiceProvider.GetServices<IHostedService>().OfType<ModuleEventReader>().Single();
            await reader.StartAsync(cancellationToken);
            return new RunningReader(reader, scope.ServiceProvider.GetRequiredService<IEventBus>());
        }

        public Task PublishAsync(ProductDiscontinuedModuleEvent moduleEvent, CancellationToken cancellationToken) =>
            bus.PublishAsync(moduleEvent, cancellationToken);

        public async ValueTask DisposeAsync() => await reader.StopAsync(CancellationToken.None);
    }

    /// <summary>
    /// Fails the save after the database ran its updates, so an order that stays open was rolled
    /// back rather than never written.
    /// </summary>
    private sealed class FailingUpdate : DbCommandInterceptor, IDbContextOptionsConfiguration<OrdersDbContext>
    {
        public const string Message = "The update failed on purpose.";

        public static Action<IServiceCollection> Register() =>
            services => services.AddSingleton<IDbContextOptionsConfiguration<OrdersDbContext>>(new FailingUpdate());

        public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder.AddInterceptors(this);

        public override ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            DbDataReader result,
            CancellationToken cancellationToken = default) =>
            command.CommandText.Contains("UPDATE", StringComparison.Ordinal)
                ? throw new InvalidOperationException(Message)
                : ValueTask.FromResult(result);
    }
}
