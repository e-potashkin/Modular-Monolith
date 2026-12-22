using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ModularMonolith.Modules.Catalog.Infrastructure.Persistence;
using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using Npgsql;

namespace ModularMonolith.Modules.Catalog.IntegrationTests;

/// <summary>
/// AC-19: what the module's migration creates and removes, read back from a real server. It runs
/// on a database of its own, so the revert cannot disturb the tests that share the container.
/// </summary>
[NotInParallel(nameof(CatalogDatabase))]
public sealed class CatalogMigrationTests
{
    [Test]
    public async Task The_migration_creates_the_designed_table_reverts_it_and_applies_again(CancellationToken cancellationToken)
    {
        CatalogDatabase.SkipIfUnavailable();
        await using var context = await NewDatabaseAsync("catalog_revert", cancellationToken);
        var migrator = context.GetService<IMigrator>();

        await migrator.MigrateAsync(cancellationToken: cancellationToken);

        await Assert.That(await TablesAsync(context, cancellationToken))
            .IsEquivalentTo(["catalog.__EFMigrationsHistory", "catalog.products"]);
        await Assert.That(await ColumnsAsync(context, cancellationToken)).IsEquivalentTo(
        [
            "Id:uuid:NO:none",
            "Name:character varying(200):NO:none",
            "Price:numeric:NO:none",
            "Status:integer:NO:none",
        ]);
        await Assert.That(await IndexesAsync(context, cancellationToken)).IsEquivalentTo(
        [
            """CREATE UNIQUE INDEX "PK_products" ON catalog.products USING btree ("Id")""",
            """CREATE INDEX "IX_products_Name_Id" ON catalog.products USING btree ("Name", "Id")""",
        ]);

        await migrator.MigrateAsync(Migration.InitialDatabase, cancellationToken);

        await Assert.That(await TablesAsync(context, cancellationToken)).IsEquivalentTo(["catalog.__EFMigrationsHistory"]);

        await migrator.MigrateAsync(cancellationToken: cancellationToken);

        await Assert.That(await TablesAsync(context, cancellationToken)).Contains("catalog.products");
    }

    [Test]
    public async Task The_module_has_one_migration_and_the_model_has_no_change_it_misses()
    {
        await using var context = new CatalogDbContextFactory().CreateDbContext([]);

        await Assert.That(context.Database.GetMigrations().Single()).EndsWith("_InitialCreate");
        await Assert.That(context.Database.HasPendingModelChanges()).IsFalse();
    }

    private static async Task<CatalogDbContext> NewDatabaseAsync(string name, CancellationToken cancellationToken)
    {
        await using var admin = new NpgsqlConnection(CatalogDatabase.ConnectionString);
        await admin.OpenAsync(cancellationToken);
        await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
        await create.ExecuteNonQueryAsync(cancellationToken);

        var connection = new NpgsqlConnectionStringBuilder(CatalogDatabase.ConnectionString) { Database = name };
        var builder = new DbContextOptionsBuilder<CatalogDbContext>();
        ModuleDataAccess.ConfigureOptions(builder, connection.ConnectionString, CatalogDbContext.SchemaName);
        return new CatalogDbContext(builder.Options);
    }

    private static Task<List<string>> TablesAsync(CatalogDbContext context, CancellationToken cancellationToken) =>
        context.Database.SqlQueryRaw<string>(
            """
            SELECT table_schema || '.' || table_name AS "Value" FROM information_schema.tables
            WHERE table_schema NOT IN ('pg_catalog', 'information_schema')
            """).ToListAsync(cancellationToken);

    private static Task<List<string>> ColumnsAsync(CatalogDbContext context, CancellationToken cancellationToken) =>
        context.Database.SqlQueryRaw<string>(
            """
            SELECT a.attname || ':' || format_type(a.atttypid, a.atttypmod) || ':'
                || CASE WHEN a.attnotnull THEN 'NO' ELSE 'YES' END || ':'
                || CASE WHEN a.atthasdef THEN 'default' ELSE 'none' END AS "Value"
            FROM pg_attribute a
            WHERE a.attrelid = 'catalog.products'::regclass AND a.attnum > 0 AND NOT a.attisdropped
            """).ToListAsync(cancellationToken);

    private static Task<List<string>> IndexesAsync(CatalogDbContext context, CancellationToken cancellationToken) =>
        context.Database.SqlQueryRaw<string>(
            """SELECT indexdef AS "Value" FROM pg_indexes WHERE schemaname = 'catalog' AND tablename = 'products'""")
            .ToListAsync(cancellationToken);
}
