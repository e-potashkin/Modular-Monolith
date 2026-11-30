using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// T8: the retry-safe placement against a real server and the real domain-event dispatcher. Every
/// assertion reads state back through a context of its own. The concurrent race itself (AC-04b) is
/// T12's; here the loss of the race is simulated deterministically, so the path after a unique
/// violation is exercised without threads.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class PlaceOrderHandlerTests
{
    private const string Reference = "REF-000123";

    private static readonly OrderLine First = new(Guid.Parse("11111111-aaaa-4aaa-8aaa-000000000001"), 2);
    private static readonly OrderLine Second = new(Guid.Parse("11111111-aaaa-4aaa-8aaa-000000000002"), 5);
    private static readonly OrderLine Third = new(Guid.Parse("11111111-aaaa-4aaa-8aaa-000000000003"), 1);

    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task A_new_reference_records_the_order_with_its_lines_and_the_systems_moment(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();

        var result = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);

        var stored = (await PlaceOrderHarness.StoredAsync(cancellationToken)).Single();
        await Assert.That(result.IsError).IsFalse();
        await Assert.That(stored.Id).IsEqualTo(result.Value);
        await Assert.That(stored.Reference).IsEqualTo(Reference);
        await Assert.That(stored.PlacedOn.ToUnixTimeMilliseconds()).IsEqualTo(PlaceOrderHarness.Now.ToUnixTimeMilliseconds());
        await Assert.That(stored.Status).IsEqualTo(OrderStatus.Placed);
        await Assert.That(stored.FollowUpPending).IsFalse();
        await Assert.That(stored.Lines).IsEquivalentTo([First, Second]);
    }

    [Test]
    public async Task Product_identifiers_are_recorded_as_given_and_resolved_against_nothing(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();

        // Not version 7, and naming nothing this service holds: the module has no product data to check.
        OrderLine[] lines = [new(Guid.NewGuid(), 4), new(Guid.NewGuid(), 9)];

        var result = await harness.PlaceAsync(Reference, lines, cancellationToken);

        var stored = (await PlaceOrderHarness.StoredAsync(cancellationToken)).Single();
        await Assert.That(result.IsError).IsFalse();
        await Assert.That(stored.Lines).IsEquivalentTo(lines);
    }

    [Test]
    public async Task Placing_delivers_the_placed_event_to_its_handlers_after_the_commit(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();

        var result = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);

        // The handler must not open an explicit transaction around the insert: the dispatcher defers
        // while one is open, and the event would never reach these handlers.
        var call = harness.Probe.Calls.Single();
        await Assert.That(call.OrderId).IsEqualTo(result.Value);
        await Assert.That(call.LineCount).IsEqualTo(2);
        await Assert.That(call.RowCommittedAndVisible).IsTrue();
    }

    [Test]
    public async Task The_same_placement_twice_leaves_one_order_and_returns_the_first_identifier(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();

        var first = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);
        var retry = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);

        var stored = await PlaceOrderHarness.StoredAsync(cancellationToken);
        await Assert.That(retry.IsError).IsFalse();
        await Assert.That(retry.Value).IsEqualTo(first.Value);
        await Assert.That(stored.Count).IsEqualTo(1);
        await Assert.That(stored[0].Id).IsEqualTo(first.Value);

        // A retry of a finished placement owes nothing: the event is not raised a second time.
        await Assert.That(harness.Probe.Calls.Count).IsEqualTo(1);
    }

    [Test]
    public async Task The_same_lines_in_a_different_order_are_the_same_placement(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();

        var first = await harness.PlaceAsync(Reference, [First, Second, Third], cancellationToken);
        var retry = await harness.PlaceAsync(Reference, [Third, First, Second], cancellationToken);

        await Assert.That(retry.IsError).IsFalse();
        await Assert.That(retry.Value).IsEqualTo(first.Value);
        await Assert.That((await PlaceOrderHarness.StoredAsync(cancellationToken)).Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("a different quantity")]
    [Arguments("a different product")]
    [Arguments("an extra line")]
    [Arguments("a missing line")]
    public async Task A_reference_reused_for_different_lines_is_refused_and_no_second_order_exists(
        string variant,
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var first = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);

        OrderLine[] different = variant switch
        {
            "a different quantity" => [First, Second with { Quantity = 6 }],
            "a different product" => [First, Second with { ProductId = Third.ProductId }],
            "an extra line" => [First, Second, Third],
            _ => [First],
        };

        var refused = await harness.PlaceAsync(Reference, different, cancellationToken);

        var stored = await PlaceOrderHarness.StoredAsync(cancellationToken);
        await Assert.That(refused.IsError).IsTrue();
        await Assert.That(refused.FirstError.Code).IsEqualTo("Orders.ReferenceAlreadyUsed");
        await Assert.That(refused.FirstError.Type).IsEqualTo(ErrorType.Conflict);
        await Assert.That(stored.Count).IsEqualTo(1);
        await Assert.That(stored[0].Id).IsEqualTo(first.Value);
        await Assert.That(stored[0].Lines).IsEquivalentTo([First, Second]);
    }

    // The two tests below are not the concurrent race: they fix its outcome. A rival placement
    // commits between this attempt's check-read and its insert, so the insert meets the unique
    // index. PostgreSQL aborts the whole transaction on that error, so the recovery must read the
    // winner on a clean transaction. Nothing here depends on timing, so it fails the same way on
    // every run rather than only under load. Real parallel attempts are T12's.
    [Test]
    public async Task Losing_the_race_with_identical_lines_answers_success_with_the_winners_identifier(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var rival = new RivalPlacementInterceptor(Reference, [First, Second]);
        await using var harness = PlaceOrderHarness.Create(rival.Register);

        var result = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);

        var stored = await PlaceOrderHarness.StoredAsync(cancellationToken);
        await Assert.That(rival.Fired).IsTrue();
        await Assert.That(result.IsError).IsFalse();
        await Assert.That(result.Value).IsEqualTo(rival.RivalId);
        await Assert.That(stored.Count).IsEqualTo(1);
        await Assert.That(stored[0].Id).IsEqualTo(rival.RivalId);

        // The loser's insert never committed, so no event of its own was delivered.
        await Assert.That(harness.Probe.Calls.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Losing_the_race_with_different_lines_is_refused_and_one_order_exists(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var rival = new RivalPlacementInterceptor(Reference, [First]);
        await using var harness = PlaceOrderHarness.Create(rival.Register);

        var result = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);

        var stored = await PlaceOrderHarness.StoredAsync(cancellationToken);
        await Assert.That(rival.Fired).IsTrue();
        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Code).IsEqualTo("Orders.ReferenceAlreadyUsed");
        await Assert.That(stored.Count).IsEqualTo(1);
        await Assert.That(stored[0].Lines).IsEquivalentTo([First]);
    }

    [Test]
    public async Task A_handler_failing_after_the_commit_leaves_the_order_marked_and_names_it_in_the_answer(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        harness.Probe.Failing = true;

        var result = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);

        var stored = (await PlaceOrderHarness.StoredAsync(cancellationToken)).Single();
        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Code).IsEqualTo("Orders.FollowUpIncomplete");
        await Assert.That(result.FirstError.Type).IsEqualTo(ErrorType.Failure);
        await Assert.That(result.FirstError.Metadata).IsNotNull();
        await Assert.That(result.FirstError.Metadata!["orderId"]).IsEqualTo(stored.Id);
        await Assert.That(stored.FollowUpPending).IsTrue();
        await Assert.That(stored.Lines).IsEquivalentTo([First, Second]);
    }

    [Test]
    public async Task A_retry_while_the_follow_up_still_fails_reports_the_same_order_incomplete_again(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        harness.Probe.Failing = true;
        await harness.PlaceAsync(Reference, [First, Second], cancellationToken);

        var retry = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);

        var stored = await PlaceOrderHarness.StoredAsync(cancellationToken);
        await Assert.That(retry.IsError).IsTrue();
        await Assert.That(retry.FirstError.Code).IsEqualTo("Orders.FollowUpIncomplete");
        await Assert.That(retry.FirstError.Metadata!["orderId"]).IsEqualTo(stored.Single().Id);
        await Assert.That(stored.Single().FollowUpPending).IsTrue();

        // The retry attempted the follow-up again: it raised the event and saved.
        await Assert.That(harness.Probe.Calls.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_retry_once_the_follow_up_succeeds_returns_the_first_identifier_and_clears_the_mark(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        harness.Probe.Failing = true;
        var failed = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);
        await Assert.That(failed.IsError).IsTrue();
        var orderId = (Guid)failed.FirstError.Metadata!["orderId"];
        harness.Probe.Failing = false;

        var retry = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);

        var stored = await PlaceOrderHarness.StoredAsync(cancellationToken);
        await Assert.That(retry.IsError).IsFalse();
        await Assert.That(retry.Value).IsEqualTo(orderId);
        await Assert.That(stored.Count).IsEqualTo(1);
        await Assert.That(stored[0].FollowUpPending).IsFalse();
        await Assert.That(harness.Probe.Calls.Count).IsEqualTo(2);

        // The work is done now, so a further retry owes none and does not repeat it.
        var again = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);
        await Assert.That(again.Value).IsEqualTo(orderId);
        await Assert.That(harness.Probe.Calls.Count).IsEqualTo(2);
    }

    // Only a unique violation means "another attempt took the reference". Any other database failure
    // is not a retry and must surface, not be answered as success or refusal. A reference longer than
    // its column fails with SQLSTATE 22001; the validator would stop it first, so the handler is
    // built directly to let the database be the one that refuses.
    [Test]
    public async Task A_database_failure_that_is_not_a_unique_violation_is_not_treated_as_a_lost_race(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        // Provoked directly rather than through an over-long reference: the aggregate refuses
        // that before any SQL runs, and relying on a column overflow tested the column as much
        // as the filter. A fabricated non-23505 failure tests only what this is about.
        var impostor = new NotAUniqueViolation();
        await using var harness = PlaceOrderHarness.Create(impostor.Register);
        await using var scope = harness.CreateScope();
        var handler = ActivatorUtilities.CreateInstance<ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder.PlaceOrderCommandHandler>(
            scope.ServiceProvider);

        await Assert.That(async () => await handler.Handle(
            new ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder.PlaceOrderCommand("REF-NOT-UNIQUE-VIOLATION", [First]),
            cancellationToken)).Throws<DbUpdateException>();

        await Assert.That((await PlaceOrderHarness.StoredAsync(cancellationToken)).Count).IsEqualTo(0);
        await Assert.That(harness.Probe.Calls.Count).IsEqualTo(0);
    }

    /// <summary>
    /// Commits a rival placement for the same reference just before this attempt's own insert, once.
    /// It stands in for the other half of a race, deterministically.
    /// </summary>
    private sealed class RivalPlacementInterceptor(string reference, IReadOnlyCollection<OrderLine> rivalLines)
        : Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesInterceptor
    {
        public bool Fired { get; private set; }

        public Guid RivalId { get; private set; }

        public void Register(IServiceCollection services) =>
            services.AddDbContext<OrdersDbContext>(options => options.AddInterceptors(this));

        public override async ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> SavingChangesAsync(
            Microsoft.EntityFrameworkCore.Diagnostics.DbContextEventData eventData,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            var inserting = eventData.Context!.ChangeTracker.Entries<Order>()
                .Any(entry => entry.State == EntityState.Added && entry.Entity.Reference == reference);

            if (!Fired && inserting)
            {
                Fired = true;

                // A context with no interceptors, on its own connection: it commits for real.
                await using var rival = OrdersDatabase.NewContext();
                var order = Order.Place(reference, rivalLines, PlaceOrderHarness.Now).Value;
                rival.Set<Order>().Add(order);
                await rival.SaveChangesAsync(cancellationToken);
                RivalId = order.Id;
            }

            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    /// <summary>Fails the insert with a database error that is not a unique violation.</summary>
    private sealed class NotAUniqueViolation : SaveChangesInterceptor
    {
        public void Register(IServiceCollection services) =>
            services.AddDbContext<OrdersDbContext>(options => options.AddInterceptors(this));

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            throw new DbUpdateException(
                "the database refused the insert for a reason that is not a unique violation",
                new Npgsql.PostgresException("out of disk", "FATAL", "FATAL", "53100"));
    }
}
