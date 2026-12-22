-- example-modules-catalog-orders — staged migration 01 of 02
-- DESIGN ARTIFACT. This repository migrates with EF Core, module-owned
-- (AGENTS.md, .claude/rules/database.md). Do not apply this file and do not copy
-- it into a migrations folder. It states the DDL that
--   dotnet ef migrations add InitialCreate --context CatalogDbContext
-- must produce once the Product aggregate is modelled and ProductConfiguration
-- maps it. Review the generated migration against this file.
--
-- This is the Catalog module's first migration. EF creates the migrations-history
-- table "__EFMigrationsHistory" in the catalog schema by itself; no statement
-- here creates it.

CREATE SCHEMA IF NOT EXISTS catalog;

CREATE TABLE IF NOT EXISTS catalog.products (
    "Id"     uuid                   NOT NULL,
    "Name"   character varying(200) NOT NULL,
    "Price"  numeric                NOT NULL,
    "Status" integer                NOT NULL,

    CONSTRAINT "PK_products" PRIMARY KEY ("Id")
);

-- The list reads one page ordered by name and then by product identifier
-- (AC-05, ADR-0015). This index holds the rows in that order. It is not unique:
-- two products may share a name (AC-01), and Id only breaks the tie.
CREATE INDEX IF NOT EXISTS "IX_products_Name_Id"
    ON catalog.products ("Name", "Id");

-- No precision on Price. The spec sets no largest price and no rule on decimal
-- places, and unconstrained numeric is the provider's default for decimal.
--
-- No CHECK on Price and no CHECK on Status. AC-02 refuses a negative price in
-- the FluentValidation validator, and this repository uses no CHECK constraints.
--
-- No DEFAULT on any column. The application writes every column on insert.
--
-- No UNIQUE on Name. AC-01 accepts a name that another product carries.
