using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularMonolith.Modules.Catalog.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261228123922_UniqueProductName : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Rows stored before names were unique. The oldest keeps the name, and each other one gets its
        // identifier behind it, so the index below can be built and nothing is lost.
        migrationBuilder.Sql(
            """
            UPDATE catalog.products SET "Name" = btrim("Name") WHERE "Name" <> btrim("Name");

            UPDATE catalog.products AS product
            SET "Name" = left(product."Name", 161) || ' (' || product."Id" || ')'
            FROM (
                SELECT "Id", row_number() OVER (PARTITION BY lower("Name") ORDER BY "Id") AS position
                FROM catalog.products) AS ranked
            WHERE product."Id" = ranked."Id" AND ranked.position > 1;
            """);

        // In SQL, because the EF model cannot declare an index over an expression.
        migrationBuilder.Sql("""CREATE UNIQUE INDEX "IX_products_Name_Lower" ON catalog.products (lower("Name"));""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""DROP INDEX catalog."IX_products_Name_Lower";""");
}
