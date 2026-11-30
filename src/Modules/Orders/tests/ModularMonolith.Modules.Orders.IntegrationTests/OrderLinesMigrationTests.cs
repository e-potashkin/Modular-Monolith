using Microsoft.EntityFrameworkCore;
using ModularMonolith.Modules.Orders.Domain.Entities;
using Npgsql;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Entities.Order;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// The order_lines table the module's second migration creates, read back from a real server,
/// and an order with its lines round-tripped through the context (AC-02b, AC-14).
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class OrderLinesMigrationTests
{
    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task The_module_has_a_CreateOrderLines_migration()
    {
        await using var context = OrdersDatabase.NewContext();

        await Assert.That(context.Database.GetMigrations().Any(name => name.EndsWith("_CreateOrderLines", StringComparison.Ordinal)))
            .IsTrue();
    }

    [Test]
    public async Task Table_has_three_required_typed_columns(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        var columns = await QueryAsync<string>(
            """
            SELECT column_name || ':' || data_type || ':' || is_nullable AS "Value"
            FROM information_schema.columns WHERE table_schema = 'orders' AND table_name = 'order_lines'
            """,
            cancellationToken);

        await Assert.That(columns).IsEquivalentTo(["OrderId:uuid:NO", "ProductId:uuid:NO", "Quantity:integer:NO"]);
    }

    [Test]
    public async Task Primary_key_is_order_id_then_product_id_and_no_other_index_exists(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        var key = await QueryAsync<string>(
            """
            SELECT a.attname AS "Value" FROM pg_index i
            CROSS JOIN LATERAL unnest(i.indkey) WITH ORDINALITY AS k(attnum, position)
            JOIN pg_attribute a ON a.attrelid = i.indrelid AND a.attnum = k.attnum
            WHERE i.indrelid = 'orders.order_lines'::regclass AND i.indisprimary
            ORDER BY k.position
            """,
            cancellationToken);
        var indexes = await QueryAsync<string>(
            """SELECT indexname AS "Value" FROM pg_indexes WHERE schemaname = 'orders' AND tablename = 'order_lines'""",
            cancellationToken);

        await Assert.That(key).IsEquivalentTo(["OrderId", "ProductId"]);
        await Assert.That(key[0]).IsEqualTo("OrderId");
        await Assert.That(indexes).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Foreign_key_points_at_the_orders_table_and_cascades_on_delete(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        var foreignKeys = await QueryAsync<string>(
            """
            SELECT c.confrelid::regclass::text || ':' || c.confdeltype::text AS "Value"
            FROM pg_constraint c WHERE c.conrelid = 'orders.order_lines'::regclass AND c.contype = 'f'
            """,
            cancellationToken);

        await Assert.That(foreignKeys).IsEquivalentTo(["orders.orders:c"]);
    }

    [Test]
    public async Task Table_has_no_check_constraint(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        var checks = await QueryAsync<string>(
            """
            SELECT conname AS "Value" FROM pg_constraint
            WHERE conrelid = 'orders.order_lines'::regclass AND contype = 'c'
            """,
            cancellationToken);

        await Assert.That(checks).IsEmpty();
    }

    [Test]
    public async Task An_order_with_its_lines_round_trips_through_a_fresh_context(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        var lines = new[]
        {
            new OrderLine(Guid.CreateVersion7(), 1),
            new OrderLine(Guid.CreateVersion7(), 7),
            new OrderLine(Guid.CreateVersion7(), 10_000),
        };
        var order = Aggregate.Place("round-trip", lines, new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero)).Value;

        await using (var writing = OrdersDatabase.NewContext())
        {
            writing.Set<Aggregate>().Add(order);
            await writing.SaveChangesAsync(cancellationToken);
        }

        await using var reading = OrdersDatabase.NewContext();
        var stored = await reading.Set<Aggregate>().SingleAsync(cancellationToken);

        await Assert.That(stored.Lines).IsEquivalentTo(lines);
    }

    [Test]
    public async Task The_database_refuses_two_lines_for_one_product(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        var productId = Guid.CreateVersion7();
        var order = Aggregate.Place("duplicate-product", [new OrderLine(productId, 1)], DateTimeOffset.UnixEpoch).Value;
        await using (var writing = OrdersDatabase.NewContext())
        {
            writing.Set<Aggregate>().Add(order);
            await writing.SaveChangesAsync(cancellationToken);
        }

        await using var connection = new NpgsqlConnection(OrdersDatabase.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            """INSERT INTO orders.order_lines ("OrderId", "ProductId", "Quantity") VALUES (@order, @product, 2)""",
            connection);
        command.Parameters.AddWithValue("order", order.Id);
        command.Parameters.AddWithValue("product", productId);

        var refusal = await Assert.That(async () => await command.ExecuteNonQueryAsync(cancellationToken))
            .Throws<PostgresException>();

        await Assert.That(refusal!.SqlState).IsEqualTo(PostgresErrorCodes.UniqueViolation);
    }

    [Test]
    public async Task Deleting_an_order_deletes_its_lines(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        var order = Aggregate.Place(
            "cascade",
            [new OrderLine(Guid.CreateVersion7(), 2), new OrderLine(Guid.CreateVersion7(), 3)],
            DateTimeOffset.UnixEpoch).Value;
        await using (var writing = OrdersDatabase.NewContext())
        {
            writing.Set<Aggregate>().Add(order);
            await writing.SaveChangesAsync(cancellationToken);
        }

        await using var connection = new NpgsqlConnection(OrdersDatabase.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        var before = await CountLinesAsync(connection, cancellationToken);

        await using (var delete = new NpgsqlCommand("""DELETE FROM orders.orders WHERE "Id" = @id""", connection))
        {
            delete.Parameters.AddWithValue("id", order.Id);
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        await Assert.That(before).IsEqualTo(2L);
        await Assert.That(await CountLinesAsync(connection, cancellationToken)).IsEqualTo(0L);
    }

    private static async Task<long> CountLinesAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT count(*) FROM orders.order_lines", connection);

        return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task<List<T>> QueryAsync<T>(string sql, CancellationToken cancellationToken)
    {
        await using var context = OrdersDatabase.NewContext();

        return await context.Database.SqlQueryRaw<T>(sql).ToListAsync(cancellationToken);
    }
}
