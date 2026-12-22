using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using Npgsql;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// AC-19: what the module's migration creates and removes, read back from a real server. It runs
/// on a database of its own, so the revert cannot disturb the tests that share the container.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class OrdersMigrationTests
{
    [Test]
    public async Task The_migration_creates_the_designed_tables_reverts_them_and_applies_again(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();
        await using var context = await NewDatabaseAsync("orders_revert", cancellationToken);
        var migrator = context.GetService<IMigrator>();

        await migrator.MigrateAsync(cancellationToken: cancellationToken);

        await Assert.That(await TablesAsync(context, cancellationToken))
            .IsEquivalentTo(["orders.__EFMigrationsHistory", "orders.orders", "orders.order_lines"]);
        await Assert.That(await ColumnsAsync(context, cancellationToken)).IsEquivalentTo(
        [
            "orders.Id:uuid:NO:none",
            "orders.PlacedOn:timestamp with time zone:NO:none",
            "orders.Status:integer:NO:none",
            "order_lines.OrderId:uuid:NO:none",
            "order_lines.ProductId:uuid:NO:none",
            "order_lines.Quantity:integer:NO:none",
            "order_lines.Price:numeric:NO:none",
        ]);
        await Assert.That(await IndexesAsync(context, cancellationToken)).IsEquivalentTo(
        [
            """CREATE UNIQUE INDEX "PK_orders" ON orders.orders USING btree ("Id")""",
            """CREATE UNIQUE INDEX "PK_order_lines" ON orders.order_lines USING btree ("OrderId", "ProductId")""",
            """CREATE INDEX "IX_order_lines_ProductId" ON orders.order_lines USING btree ("ProductId")""",
        ]);
        await Assert.That(await ForeignKeysAsync(context, cancellationToken)).IsEquivalentTo(
            ["""FOREIGN KEY ("OrderId") REFERENCES orders.orders("Id") ON DELETE CASCADE"""]);

        await migrator.MigrateAsync(Migration.InitialDatabase, cancellationToken);

        await Assert.That(await TablesAsync(context, cancellationToken)).IsEquivalentTo(["orders.__EFMigrationsHistory"]);

        await migrator.MigrateAsync(cancellationToken: cancellationToken);

        await Assert.That(await TablesAsync(context, cancellationToken)).Contains("orders.order_lines");
    }

    [Test]
    public async Task The_module_has_one_migration_and_the_model_has_no_change_it_misses()
    {
        await using var context = new OrdersDbContextFactory().CreateDbContext([]);

        await Assert.That(context.Database.GetMigrations().Single()).EndsWith("_InitialCreate");
        await Assert.That(context.Database.HasPendingModelChanges()).IsFalse();
    }

    private static async Task<OrdersDbContext> NewDatabaseAsync(string name, CancellationToken cancellationToken)
    {
        await using var admin = new NpgsqlConnection(OrdersDatabase.ConnectionString);
        await admin.OpenAsync(cancellationToken);
        await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
        await create.ExecuteNonQueryAsync(cancellationToken);

        var connection = new NpgsqlConnectionStringBuilder(OrdersDatabase.ConnectionString) { Database = name };
        var builder = new DbContextOptionsBuilder<OrdersDbContext>();
        ModuleDataAccess.ConfigureOptions(builder, connection.ConnectionString, OrdersDbContext.SchemaName);
        return new OrdersDbContext(builder.Options);
    }

    private static Task<List<string>> TablesAsync(OrdersDbContext context, CancellationToken cancellationToken) =>
        context.Database.SqlQueryRaw<string>(
            """
            SELECT table_schema || '.' || table_name AS "Value" FROM information_schema.tables
            WHERE table_schema NOT IN ('pg_catalog', 'information_schema')
            """).ToListAsync(cancellationToken);

    private static Task<List<string>> ColumnsAsync(OrdersDbContext context, CancellationToken cancellationToken) =>
        context.Database.SqlQueryRaw<string>(
            """
            SELECT c.relname || '.' || a.attname || ':' || format_type(a.atttypid, a.atttypmod) || ':'
                || CASE WHEN a.attnotnull THEN 'NO' ELSE 'YES' END || ':'
                || CASE WHEN a.atthasdef THEN 'default' ELSE 'none' END AS "Value"
            FROM pg_attribute a JOIN pg_class c ON c.oid = a.attrelid
            WHERE a.attrelid IN ('orders.orders'::regclass, 'orders.order_lines'::regclass) AND a.attnum > 0 AND NOT a.attisdropped
            """).ToListAsync(cancellationToken);

    private static Task<List<string>> IndexesAsync(OrdersDbContext context, CancellationToken cancellationToken) =>
        context.Database.SqlQueryRaw<string>(
            """SELECT indexdef AS "Value" FROM pg_indexes WHERE schemaname = 'orders' AND tablename <> '__EFMigrationsHistory'""")
            .ToListAsync(cancellationToken);

    private static Task<List<string>> ForeignKeysAsync(OrdersDbContext context, CancellationToken cancellationToken) =>
        context.Database.SqlQueryRaw<string>("""SELECT pg_get_constraintdef(oid) AS "Value" FROM pg_constraint WHERE contype = 'f'""")
            .ToListAsync(cancellationToken);
}
