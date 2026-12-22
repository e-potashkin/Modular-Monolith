using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;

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

    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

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
            var inserting = eventData.Context!.ChangeTracker.Entries<Order>()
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
}
