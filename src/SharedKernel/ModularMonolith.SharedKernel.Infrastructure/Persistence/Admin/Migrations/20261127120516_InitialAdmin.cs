using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence.Admin.Migrations;

/// <inheritdoc />
public partial class _20261127120516_InitialAdmin : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "admin");

        migrationBuilder.CreateTable(
            name: "tenants",
            schema: "admin",
            columns: table => new
            {
                Id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                ConnectionString = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tenants", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_tenants_IsEnabled",
            schema: "admin",
            table: "tenants",
            column: "IsEnabled");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tenants",
            schema: "admin");
    }
}
