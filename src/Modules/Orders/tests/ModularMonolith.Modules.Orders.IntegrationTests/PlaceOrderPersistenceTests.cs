using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.ValueObjects;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// The example operation against a real server, on the module's own schema. The assertions read
/// the row back from the database: a mapping error or a constraint violation surfaces here and
/// nowhere else.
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

        // The handler's dependencies are the container's business, so the test composes the module
        // as the host does and places through the mediator rather than constructing the handler.
        await using var harness = PlaceOrderHarness.Create();
        var placedOn = PlaceOrderHarness.Now;
        var line = OrderLine.Create(Guid.CreateVersion7(), Quantity.Create(3).Value, FakeProductAvailabilityService.Price).Value;

        var result = await harness.PlaceAsync([line], cancellationToken);

        await using var reading = OrdersDatabase.NewContext();
        var stored = await reading.Set<Order>().SingleAsync();

        await Assert.That(result.IsError).IsFalse();
        await Assert.That(stored.Id).IsEqualTo(result.Value);
        await Assert.That(stored.PlacedOn.ToUnixTimeMilliseconds()).IsEqualTo(placedOn.ToUnixTimeMilliseconds());
    }

    /// <summary>The database holds a plain integer, so the read checks it again.</summary>
    /// <param name="cancellationToken">Observed throughout.</param>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_stored_quantity_out_of_range_fails_the_read_instead_of_reaching_the_domain(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var harness = PlaceOrderHarness.Create();
        await harness.PlaceAsync(
            [OrderLine.Create(Guid.CreateVersion7(), Quantity.Create(3).Value, FakeProductAvailabilityService.Price).Value],
            cancellationToken);
        await using var context = OrdersDatabase.NewContext();
        await context.Database.ExecuteSqlRawAsync("""UPDATE orders.order_lines SET "Quantity" = 0""", cancellationToken);

        await Assert.That(async () => await context.Set<Order>().SingleAsync(cancellationToken))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task The_modules_migrations_created_its_schema_and_its_own_history_table(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        await using var context = OrdersDatabase.NewContext();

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
}
