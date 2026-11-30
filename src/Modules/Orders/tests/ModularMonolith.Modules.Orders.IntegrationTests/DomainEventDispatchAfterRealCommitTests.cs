using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.SharedKernel.Application.Persistence;

using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// Closes the gap T2's unit tests left. They simulated the hook order, so they could not show that
/// EF raises <c>SavedChangesAsync</c> only after a real commit and <c>SaveChangesFailedAsync</c> on
/// a real rollback. Here the dispatcher is the registered one, the server is real, and the handler
/// looks for the row from a separate connection at the moment it runs.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class DomainEventDispatchAfterRealCommitTests
{
    private static readonly OrderLine Line = new(Guid.Parse("22222222-bbbb-4bbb-8bbb-000000000001"), 3);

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
        var order = Aggregate.Place("REF-COMMIT", [Line], PlaceOrderHarness.Now).Value;

        scope.ServiceProvider.GetRequiredService<IRepository<Aggregate>>().Add(order);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(cancellationToken);

        var call = harness.Probe.Calls.Single();
        await Assert.That(call.OrderId).IsEqualTo(order.Id);
        await Assert.That(call.RowCommittedAndVisible).IsTrue();
    }

    [Test]
    public async Task A_save_the_database_refuses_reaches_no_handler_and_changes_nothing(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();

        await using (var winner = OrdersDatabase.NewContext())
        {
            winner.Set<Aggregate>().Add(Aggregate.Place("REF-TAKEN", [Line], PlaceOrderHarness.Now).Value);
            await winner.SaveChangesAsync(cancellationToken);
        }

        await using var scope = harness.CreateScope();
        var loser = Aggregate.Place("REF-TAKEN", [Line], PlaceOrderHarness.Now).Value;
        scope.ServiceProvider.GetRequiredService<IRepository<Aggregate>>().Add(loser);

        // A unique-index violation: the server rolls the save back for real.
        await Assert.That(async () => await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .SaveChangesAsync(cancellationToken)).Throws<DbUpdateException>();

        var stored = await PlaceOrderHarness.StoredAsync(cancellationToken);
        await Assert.That(harness.Probe.Calls.Count).IsEqualTo(0);
        await Assert.That(stored.Count).IsEqualTo(1);
        await Assert.That(stored.Any(order => order.Id == loser.Id)).IsFalse();
    }
}
