using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ModularMonolith.Modules.Orders.Infrastructure;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using Npgsql;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// The orders table the module's first migration creates, read back from a real server. Only DDL
/// can answer these: that the key and the unique index exist, that no default was written, that
/// the database refuses a duplicate reference (AC-04b, ADR-0002), and that the migration reverts.
/// </summary>
[NotInParallel(nameof(OrdersDatabase))]
public sealed class OrdersMigrationTests
{
    private const string Insert = """
        INSERT INTO orders.orders ("Id", "Reference", "PlacedOn", "Status", "FollowUpPending")
        VALUES (@id, @reference, now(), 0, false)
        """;

    [Before(Test)]
    public async Task ResetAsync(CancellationToken cancellationToken) =>
        await OrdersDatabase.ResetAsync(cancellationToken);

    [Test]
    public async Task The_module_has_an_InitialCreate_migration()
    {
        await using var context = OrdersDatabase.NewContext();

        await Assert.That(context.Database.GetMigrations().Any(name => name.EndsWith("_InitialCreate", StringComparison.Ordinal)))
            .IsTrue();
    }

    [Test]
    public async Task Migrations_create_only_the_orders_and_order_lines_tables_with_five_required_typed_order_columns(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        var tables = await QueryAsync<string>(
            """SELECT table_name AS "Value" FROM information_schema.tables WHERE table_schema = 'orders' AND table_name <> '__EFMigrationsHistory'""",
            cancellationToken);
        var columns = await QueryAsync<string>(
            """
            SELECT column_name || ':' || data_type || ':' || coalesce(character_maximum_length::text, '') || ':' || is_nullable AS "Value"
            FROM information_schema.columns WHERE table_schema = 'orders' AND table_name = 'orders'
            """,
            cancellationToken);

        await Assert.That(tables).IsEquivalentTo(["orders", "order_lines"]);
        await Assert.That(columns).IsEquivalentTo(
        [
            "Id:uuid::NO",
            "Reference:character varying:64:NO",
            "PlacedOn:timestamp with time zone::NO",
            "Status:integer::NO",
            "FollowUpPending:boolean::NO",
        ]);
    }

    [Test]
    public async Task No_column_carries_a_database_default(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        var defaults = await QueryAsync<string>(
            """
            SELECT column_name AS "Value" FROM information_schema.columns
            WHERE table_schema = 'orders' AND table_name = 'orders' AND column_default IS NOT NULL
            """,
            cancellationToken);

        await Assert.That(defaults).IsEmpty();
    }

    [Test]
    public async Task Id_is_the_primary_key_and_reference_has_a_unique_index(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        var key = await QueryAsync<string>(
            """
            SELECT a.attname AS "Value" FROM pg_index i
            JOIN pg_attribute a ON a.attrelid = i.indrelid AND a.attnum = ANY (i.indkey)
            WHERE i.indrelid = 'orders.orders'::regclass AND i.indisprimary
            """,
            cancellationToken);
        var unique = await QueryAsync<string>(
            """
            SELECT a.attname AS "Value" FROM pg_index i
            JOIN pg_attribute a ON a.attrelid = i.indrelid AND a.attnum = ANY (i.indkey)
            WHERE i.indrelid = 'orders.orders'::regclass AND i.indisunique AND NOT i.indisprimary
            """,
            cancellationToken);

        await Assert.That(key).IsEquivalentTo(["Id"]);
        await Assert.That(unique).IsEquivalentTo(["Reference"]);
    }

    [Test]
    public async Task The_database_refuses_a_second_order_with_the_same_reference(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        await using var connection = new NpgsqlConnection(OrdersDatabase.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await InsertAsync(connection, "retry-key", cancellationToken);

        var refusal = await Assert.That(async () => await InsertAsync(connection, "retry-key", cancellationToken))
            .Throws<PostgresException>();

        await Assert.That(refusal!.SqlState).IsEqualTo(PostgresErrorCodes.UniqueViolation);
    }

    [Test]
    public async Task Migration_reverts_leaving_the_schema_and_applies_again(CancellationToken cancellationToken)
    {
        OrdersDatabase.SkipIfUnavailable();

        // A database of its own, so reverting cannot disturb the tests that share the container.
        var scratch = new NpgsqlConnectionStringBuilder(OrdersDatabase.ConnectionString) { Database = "orders_revert" };
        await using (var admin = new NpgsqlConnection(OrdersDatabase.ConnectionString))
        {
            await admin.OpenAsync(cancellationToken);
            await using var create = new NpgsqlCommand("CREATE DATABASE orders_revert", admin);
            await create.ExecuteNonQueryAsync(cancellationToken);
        }

        var builder = new DbContextOptionsBuilder<OrdersDbContext>();
        ModuleDataAccess.ConfigureOptions(builder, scratch.ConnectionString, OrdersDbContext.SchemaName);
        await using var context = new OrdersDbContext(builder.Options);
        var migrator = context.GetService<IMigrator>();

        await migrator.MigrateAsync(cancellationToken: cancellationToken);
        await Assert.That(await ExistsAsync(scratch.ConnectionString, "table", cancellationToken)).IsTrue();

        await migrator.MigrateAsync("0", cancellationToken);
        await Assert.That(await ExistsAsync(scratch.ConnectionString, "table", cancellationToken)).IsFalse();
        await Assert.That(await ExistsAsync(scratch.ConnectionString, "schema", cancellationToken)).IsTrue();

        await migrator.MigrateAsync(cancellationToken: cancellationToken);
        await Assert.That(await ExistsAsync(scratch.ConnectionString, "table", cancellationToken)).IsTrue();
    }

    private static async Task InsertAsync(NpgsqlConnection connection, string reference, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(Insert, connection);
        command.Parameters.AddWithValue("id", Guid.CreateVersion7());
        command.Parameters.AddWithValue("reference", reference);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<bool> ExistsAsync(string connectionString, string kind, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            kind == "table"
                ? "SELECT to_regclass('orders.orders') IS NOT NULL"
                : "SELECT EXISTS (SELECT 1 FROM information_schema.schemata WHERE schema_name = 'orders')",
            connection);

        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task<List<T>> QueryAsync<T>(string sql, CancellationToken cancellationToken)
    {
        await using var context = OrdersDatabase.NewContext();

        return await context.Database.SqlQueryRaw<T>(sql).ToListAsync(cancellationToken);
    }
}
