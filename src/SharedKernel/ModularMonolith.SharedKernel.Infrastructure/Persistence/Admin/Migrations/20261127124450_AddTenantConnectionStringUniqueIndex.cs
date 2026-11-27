using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularMonolith.SharedKernel.Infrastructure.Persistence.Admin.Migrations;

/// <inheritdoc />
public partial class _20261127124450_AddTenantConnectionStringUniqueIndex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_tenants_ConnectionString",
            schema: "admin",
            table: "tenants",
            column: "ConnectionString",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_tenants_ConnectionString",
            schema: "admin",
            table: "tenants");
    }
}
