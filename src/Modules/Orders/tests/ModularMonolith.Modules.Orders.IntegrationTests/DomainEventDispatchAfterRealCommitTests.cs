using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Application.Common;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Application.Persistence;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// Closes the gap the dispatcher's unit tests leave. They simulated the hook order, so they could not show that
/// EF raises <c>SavedChangesAsync</c> only after a real commit and <c>SaveChangesFailedAsync</c> on
/// a real rollback. Here the dispatcher is the registered one, the server is real, and the handler
/// looks for the row from a separate connection at the moment it runs.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class DomainEventDispatchAfterRealCommitTests
{
    private static readonly OrderLine Line = OrderLine.Create(Guid.Parse("22222222-bbbb-4bbb-8bbb-000000000001"), Quantity.Create(3).Value, FakeProductAvailabilityService.Price).Value;

    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task A_committing_save_reaches_a_registered_handler_with_the_row_already_committed(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        await using var scope = harness.CreateScope();
        var order = Order.Place([Line], [], PlaceOrderHarness.Now).Value;

        scope.ServiceProvider.GetRequiredService<IRepository<Order>>().Add(order);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(cancellationToken);

        var call = harness.Probe.Calls.Single();
        await Assert.That(call.OrderId).IsEqualTo(order.Id);
        await Assert.That(call.RowCommittedAndVisible).IsTrue();
    }

    [Test]
    public async Task A_failing_handler_fails_the_save_with_the_row_committed_and_is_not_run_again(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        harness.Probe.Failing = true;
        await using var scope = harness.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var order = Order.Place([Line], [], PlaceOrderHarness.Now).Value;
        scope.ServiceProvider.GetRequiredService<IRepository<Order>>().Add(order);

        await Assert.That(async () => await unitOfWork.SaveChangesAsync(cancellationToken))
            .Throws<DomainEventDispatchException>();

        await Assert.That((await PlaceOrderHarness.StoredAsync(cancellationToken)).Single().Id).IsEqualTo(order.Id);

        // A later save on the same context delivers nothing: the event is gone.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await Assert.That(harness.Probe.Calls.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_save_the_database_refuses_reaches_no_handler_and_changes_nothing(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        await using var scope = harness.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
        var order = Order.Place([Line], [], PlaceOrderHarness.Now).Value;
        context.Add(order);

        // A key another row already holds: the server rolls the save back for real.
        await using (var winner = OrdersDatabase.NewContext())
        {
            var taken = Order.Place([Line], [], PlaceOrderHarness.Now).Value;
            winner.Entry(taken).Property(o => o.Id).CurrentValue = order.Id;
            winner.Add(taken);
            await winner.SaveChangesAsync(cancellationToken);
        }

        await Assert.That(async () => await context.SaveChangesAsync(cancellationToken)).Throws<DbUpdateException>();

        await Assert.That(harness.Probe.Calls.Count).IsEqualTo(0);
        await Assert.That((await PlaceOrderHarness.StoredAsync(cancellationToken)).Count).IsEqualTo(1);
    }
}
