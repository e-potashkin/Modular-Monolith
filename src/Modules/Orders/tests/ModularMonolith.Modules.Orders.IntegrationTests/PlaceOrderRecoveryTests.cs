using ErrorOr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;
using ModularMonolith.Modules.Orders.Domain.Events;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Application.Messaging;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// The placement path's recovery paths, against real PostgreSQL. Each of these is a route the
/// happy-path tests never take: the order is already stored when they run, so getting one wrong
/// loses work rather than refusing it.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class PlaceOrderRecoveryTests
{
    private const string Reference = "CALLER-REF-RECOVERY-0001";

    private static readonly OrderLine First = new(Guid.Parse("55555555-eeee-4eee-8eee-000000000001"), 3);

    private static readonly OrderLine Second = new(Guid.Parse("55555555-eeee-4eee-8eee-000000000002"), 7);

    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    /// <summary>
    /// AC-04 carves one exception to a retry being invisible, and AC-13b is it. The loser of a race
    /// must honour that exception too: answering success for an order whose follow-up never ran
    /// tells the caller to stop retrying, and the owed work is then lost for good.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_lost_race_whose_winner_owes_follow_up_work_reports_it_incomplete_rather_than_success(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var rival = new RivalPlacement(Reference, [First, Second], owesFollowUp: true);
        await using var harness = PlaceOrderHarness.Create(rival.Register);

        var result = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);

        await Assert.That(rival.Fired).IsTrue();
        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Code).IsEqualTo(OrderErrors.FollowUpIncomplete.Code);
        await Assert.That(result.FirstError.Metadata!["orderId"]).IsEqualTo(rival.RivalId);
        await Assert.That((await PlaceOrderHarness.StoredAsync(cancellationToken)).Count).IsEqualTo(1);
    }

    /// <summary>
    /// The mirror: a winner that owes nothing still answers success with the winner's identifier,
    /// so the test above pins the follow-up state and not merely the lost-race path.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_lost_race_whose_winner_owes_nothing_still_answers_success_with_the_winners_identifier(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var rival = new RivalPlacement(Reference, [First, Second], owesFollowUp: false);
        await using var harness = PlaceOrderHarness.Create(rival.Register);

        var result = await harness.PlaceAsync(Reference, [First, Second], cancellationToken);

        await Assert.That(rival.Fired).IsTrue();
        await Assert.That(result.IsError).IsFalse();
        await Assert.That(result.Value).IsEqualTo(rival.RivalId);
    }

    /// <summary>
    /// AC-13b's marker is what makes the retry work at all. The order is already committed when it
    /// is written, so a caller that disconnects — cancelling the request's token — must not be able
    /// to skip it: the order would then look healthy in every query while its work was never done.
    /// </summary>
    /// <param name="cancellationToken">Guards the assertions, never the request under test.</param>
    /// <returns>The running test.</returns>
    /// <param name="asCancellation">
    /// When true the handler throws the <see cref="OperationCanceledException"/> a real disconnect
    /// produces, rather than an ordinary failure; the dispatcher must treat both as a failure it
    /// records rather than one it propagates.
    /// </param>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task The_follow_up_mark_is_written_even_when_the_requests_token_is_cancelled(
        bool asCancellation,
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        using var request = new CancellationTokenSource();
        await using var harness = PlaceOrderHarness.Create(services =>
            services.AddScoped<INotificationHandler<DomainEventNotification<OrderPlaced>>>(
                _ => new CancelTheRequestHandler(request, asCancellation)));

        var result = await harness.PlaceAsync(Reference, [First], request.Token);

        var stored = (await PlaceOrderHarness.StoredAsync(cancellationToken)).Single();
        await Assert.That(request.IsCancellationRequested).IsTrue();
        await Assert.That(stored.FollowUpPending).IsTrue();
        await Assert.That(result.IsError).IsTrue();
        await Assert.That(result.FirstError.Code).IsEqualTo(OrderErrors.FollowUpIncomplete.Code);
    }

    /// <summary>
    /// The retry clears the mark once the owed work succeeds, and that write carries the order's
    /// concurrency token. Anything that moved the row first makes it fail — and it fails after the
    /// work is already done, so an unhandled exception here answers 500 for a request that
    /// finished its job.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_retry_whose_clearing_save_loses_a_race_returns_the_concurrency_error_rather_than_throwing(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var rival = new RivalClearRace();
        await using var harness = PlaceOrderHarness.Create(rival.Register);

        harness.Probe.Failing = true;
        var failed = await harness.PlaceAsync(Reference, [First], cancellationToken);
        await Assert.That(failed.IsError).IsTrue();
        var orderId = (Guid)failed.FirstError.Metadata!["orderId"];

        harness.Probe.Failing = false;
        rival.Arm(orderId);
        var retry = await harness.PlaceAsync(Reference, [First], cancellationToken);

        await Assert.That(rival.Fired).IsTrue();
        await Assert.That(retry.IsError).IsTrue();
        await Assert.That(retry.FirstError.Code).IsEqualTo(OrderErrors.OrderChangedConcurrently.Code);
    }

    /// <summary>
    /// AC-11: the product identifier is recorded as given and resolved against nothing. An
    /// uninitialised client field is the all-zero uuid, which is also the CLR default — so a
    /// value-generated key column would silently replace it with one EF invented, and the caller's
    /// AC-04 retry would then compare its lines against a product it never sent.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task An_all_zero_product_identifier_is_stored_exactly_as_it_was_sent(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        var uninitialised = new OrderLine(Guid.Empty, 4);

        var placed = await harness.PlaceAsync(Reference, [uninitialised], cancellationToken);

        await Assert.That(placed.IsError).IsFalse();
        var stored = (await PlaceOrderHarness.StoredAsync(cancellationToken)).Single();
        await Assert.That(stored.Lines.Single().ProductId).IsEqualTo(Guid.Empty);

        // And the retry still recognises its own order, rather than refusing it as a different one.
        var retry = await harness.PlaceAsync(Reference, [uninitialised], cancellationToken);
        await Assert.That(retry.IsError).IsFalse();
        await Assert.That(retry.Value).IsEqualTo(placed.Value);
    }

    /// <summary>
    /// The recovery read is what tells the reference's index from any other unique violation, since
    /// naming the provider's exception type is not this layer's to do. When no order holds the
    /// reference the violation was never ours, so the original must escape untouched rather than
    /// being answered as a lost race or re-wrapped under a cause the handler guessed at.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_unique_violation_that_is_not_the_reference_index_escapes_as_itself(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var impostor = new UniqueViolationWithNoWinner();
        await using var harness = PlaceOrderHarness.Create(impostor.Register);

        var thrown = await Assert.ThrowsAsync<DbUpdateException>(
            async () => await harness.PlaceAsync(Reference, [First], cancellationToken));

        await Assert.That(ReferenceEquals(thrown, impostor.Thrown)).IsTrue();
        await Assert.That((await PlaceOrderHarness.StoredAsync(cancellationToken)).Count).IsEqualTo(0);
    }

    /// <summary>
    /// AC-13b: the mark is the only record that follow-up work is owed, so losing it loses the work
    /// — the next retry sees a healthy order and reports success. The row carries a concurrency
    /// token, so a rival that moves it between the insert's commit and the mark would refuse that
    /// write. Re-reading and re-applying is safe here precisely because the mark is idempotent:
    /// what it asserts is still true of the row as the rival left it.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_rival_that_moves_the_row_before_the_mark_does_not_cost_the_mark(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var rival = new RivalMarkRace(onlyOnce: true);
        await using var harness = PlaceOrderHarness.Create(rival.Register);

        harness.Probe.Failing = true;
        var placed = await harness.PlaceAsync(Reference, [First], cancellationToken);

        await Assert.That(rival.Fired).IsEqualTo(1);
        await Assert.That(placed.IsError).IsTrue();
        await Assert.That(placed.FirstError.Code).IsEqualTo(OrderErrors.FollowUpIncomplete.Code);

        // The point of the task: the mark survived the race, so the owed work is still owed.
        var stored = (await PlaceOrderHarness.StoredAsync(cancellationToken)).Single();
        await Assert.That(stored.FollowUpPending).IsTrue();
    }

    /// <summary>
    /// The re-apply is bounded, so a rival that wins every attempt exhausts it. The mark is then
    /// genuinely unwritten, and the caller is told the order moved rather than being told its
    /// follow-up is owed — which would invite a retry that reports success and runs nothing.
    /// </summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_rival_that_wins_every_attempt_answers_the_concurrency_error(
        CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        var rival = new RivalMarkRace(onlyOnce: false);
        await using var harness = PlaceOrderHarness.Create(rival.Register);

        harness.Probe.Failing = true;
        var placed = await harness.PlaceAsync(Reference, [First], cancellationToken);

        await Assert.That(rival.Fired).IsGreaterThan(1);
        await Assert.That(placed.IsError).IsTrue();
        await Assert.That(placed.FirstError.Code).IsEqualTo(OrderErrors.OrderChangedConcurrently.Code);
    }

    /// <summary>
    /// Moves the order's row from another connection just before the save that writes the
    /// unfinished-follow-up mark, so that save's concurrency token is stale. With
    /// <c>onlyOnce</c> it stands aside after the first attempt, leaving the re-apply a race it can
    /// win; otherwise it wins every attempt and the budget runs out.
    /// </summary>
    /// <param name="onlyOnce">Whether to fire on the first marking save alone.</param>
    private sealed class RivalMarkRace(bool onlyOnce) : SaveChangesInterceptor
    {
        public int Fired { get; private set; }

        public void Register(IServiceCollection services) =>
            services.AddDbContext<OrdersDbContext>(options => options.AddInterceptors(this));

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            var marking = eventData.Context!.ChangeTracker.Entries<Aggregate>()
                .Where(entry => entry.State == EntityState.Modified)
                .Select(entry => entry.Entity)
                .FirstOrDefault(order => order.FollowUpPending);

            if (marking is not null && (!onlyOnce || Fired == 0))
            {
                Fired++;

                // Its own connection, so the row really moves and the marking save's token goes
                // stale. A self-assignment is enough: PostgreSQL writes a new row version for any
                // UPDATE, so xmin changes, and the move repeats as often as the test needs.
                var id = marking.Id;
                await using var other = OrdersDatabase.NewContext();
                await other.Database.ExecuteSqlAsync(
                    $"UPDATE orders.orders SET \"Status\" = \"Status\" WHERE \"Id\" = {id}",
                    cancellationToken);
            }

            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    /// <summary>Fails the insert with a unique violation that no stored order accounts for.</summary>
    private sealed class UniqueViolationWithNoWinner : SaveChangesInterceptor
    {
        public DbUpdateException? Thrown { get; private set; }

        public void Register(IServiceCollection services) =>
            services.AddDbContext<OrdersDbContext>(options => options.AddInterceptors(this));

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            var inserting = eventData.Context!.ChangeTracker.Entries<Aggregate>()
                .Any(entry => entry.State == EntityState.Added);

            if (!inserting)
            {
                return base.SavingChangesAsync(eventData, result, cancellationToken);
            }

            // The order-lines composite key raises exactly this, and leaves no order to find.
            Thrown = new DbUpdateException("A unique violation on another index.", new ImpostorViolation());
            throw Thrown;
        }

        private sealed class ImpostorViolation : System.Data.Common.DbException
        {
            public override string SqlState => "23505";
        }
    }

    /// <summary>Commits a rival placement for the same reference just before this attempt's insert, once.</summary>
    private sealed class RivalPlacement(string reference, IReadOnlyCollection<OrderLine> lines, bool owesFollowUp)
        : SaveChangesInterceptor
    {
        public bool Fired { get; private set; }

        public Guid RivalId { get; private set; }

        public void Register(IServiceCollection services) =>
            services.AddDbContext<OrdersDbContext>(options => options.AddInterceptors(this));

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            var inserting = eventData.Context!.ChangeTracker.Entries<Aggregate>()
                .Any(entry => entry.State == EntityState.Added && entry.Entity.Reference == reference);

            if (!Fired && inserting)
            {
                Fired = true;

                await using var rival = OrdersDatabase.NewContext();
                var order = Aggregate.Place(reference, lines, PlaceOrderHarness.Now).Value;
                if (owesFollowUp)
                {
                    order.MarkFollowUpPending();
                }

                rival.Set<Aggregate>().Add(order);
                await rival.SaveChangesAsync(cancellationToken);
                RivalId = order.Id;
            }

            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    /// <summary>Moves the order's row once, just before the save that would clear its follow-up mark.</summary>
    private sealed class RivalClearRace : SaveChangesInterceptor
    {
        private Guid _orderId;
        private bool _armed;

        public bool Fired { get; private set; }

        public void Arm(Guid orderId)
        {
            _orderId = orderId;
            _armed = true;
        }

        public void Register(IServiceCollection services) =>
            services.AddDbContext<OrdersDbContext>(options => options.AddInterceptors(this));

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            var clearing = eventData.Context!.ChangeTracker.Entries<Aggregate>()
                .Any(entry => entry.State == EntityState.Modified && !entry.Entity.FollowUpPending);

            if (_armed && !Fired && clearing)
            {
                Fired = true;

                // A context on its own connection moves the row, so the clearing save's token is stale.
                await using var rival = OrdersDatabase.NewContext();
                var order = await rival.Set<Aggregate>().SingleAsync(o => o.Id == _orderId, cancellationToken);
                order.Confirm(PlaceOrderHarness.Now);
                await rival.SaveChangesAsync(cancellationToken);
            }

            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    /// <summary>Cancels the request's token, then fails — a caller that disconnected mid-follow-up.</summary>
    private sealed class CancelTheRequestHandler(CancellationTokenSource request, bool asCancellation)
        : INotificationHandler<DomainEventNotification<OrderPlaced>>
    {
        public Task Handle(DomainEventNotification<OrderPlaced> notification, CancellationToken cancellationToken)
        {
            request.Cancel();
            return asCancellation
                ? throw new OperationCanceledException(request.Token)
                : throw new InvalidOperationException("The caller disconnected while the follow-up ran.");
        }
    }
}
