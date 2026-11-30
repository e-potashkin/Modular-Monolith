using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Orders.Application;
using ModularMonolith.Modules.Orders.Domain;
using ModularMonolith.Modules.Orders.Infrastructure;

using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Order;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// The example operation against a real server, on the module's own schema. The assertions read
/// the row back from the database: a mapping error or a constraint violation surfaces here and
/// nowhere else. The schema comes from the module's migrations once it has any, and from the
/// model until then.
/// </summary>
// One container and one schema are shared, and each test empties that schema before it runs, so
// two tests in flight would truncate each other's rows. TUnit runs tests in parallel by default.
[NotInParallel(nameof(OrdersDatabase))]
public sealed class PlaceOrderPersistenceTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task Placing_stores_the_aggregate_in_the_modules_own_schema(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        await using var context = OrdersDatabase.NewContext();
        var placedOn = new DateTimeOffset(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);
        var handler = new PlaceOrderCommandHandler(new OrderRepository(context), context, new FixedTimeProvider(placedOn));
        var line = new OrderLine(Guid.CreateVersion7(), 3);

        var result = await handler.Handle(new PlaceOrderCommand("reference-1", [line]), cancellationToken);

        await using var reading = OrdersDatabase.NewContext();
        var stored = await reading.Set<Aggregate>().SingleAsync();

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(stored.Id).IsEqualTo(result.Value);
        await Assert.That(stored.Reference).IsEqualTo("reference-1");
        await Assert.That(stored.PlacedOn.ToUnixTimeMilliseconds()).IsEqualTo(placedOn.ToUnixTimeMilliseconds());
    }

    [Test]
    public async Task The_modules_migrations_created_its_schema_and_its_own_history_table(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        await using var context = OrdersDatabase.NewContext();

        // A generated module has no migration yet, so there is no history table to find. This
        // test starts proving ADR-0004 the moment the author creates their first one — it is
        // skipped rather than deleted, so the rule is waiting for the schema rather than absent.
        if (!context.Database.GetMigrations().Any())
        {
            Skip.Test(
                "This module has no migration yet. Create its first one and this test proves the "
                + "history table lands in the module's own schema.");
        }

        var applied = await context.Database.GetAppliedMigrationsAsync(cancellationToken);
        var historySchema = await context.Database
            .SqlQuery<string>($"""
                SELECT table_schema AS "Value" FROM information_schema.tables
                WHERE table_name = '__EFMigrationsHistory'
                """)
            .ToListAsync(cancellationToken);

        await Assert.That(applied).IsNotEmpty();
        await Assert.That(historySchema).Contains(OrdersDbContext.SchemaName);
    }

    [Test]
    public async Task A_reference_longer_than_the_column_is_refused_by_the_database(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        await using var context = OrdersDatabase.NewContext();

        var order = Aggregate.Place(new string('x', 65), [new OrderLine(Guid.CreateVersion7(), 1)], DateTimeOffset.UtcNow).Value;
        context.Set<Aggregate>().Add(order);

        await Assert.That(async () => await context.SaveChangesAsync(cancellationToken))
            .Throws<DbUpdateException>();
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
