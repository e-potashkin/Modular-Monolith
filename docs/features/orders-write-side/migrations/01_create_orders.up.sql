-- orders-write-side — staged migration 01 of 02
-- DESIGN ARTIFACT. This repository migrates with EF Core, module-owned
-- (AGENTS.md, .claude/rules/database.md). Do not apply this file and do not copy
-- it into a migrations folder. It states the DDL that
--   dotnet ef migrations add InitialCreate
-- must produce once the Order aggregate is modelled and OrderConfiguration maps
-- it. Review the generated migration against this file.
--
-- This creates the table rather than altering one. The module generator stopped
-- emitting a module's initial migration: it cannot know the schema the author is
-- about to design. The Orders module therefore has none, and this feature's
-- first migration is the module's first migration.

CREATE SCHEMA IF NOT EXISTS orders;

CREATE TABLE IF NOT EXISTS orders.orders (
    "Id"               uuid                     NOT NULL,
    "Reference"        character varying(64)    NOT NULL,
    "PlacedOn"         timestamp with time zone NOT NULL,
    "Status"           integer                  NOT NULL,
    "FollowUpPending"  boolean                  NOT NULL,

    CONSTRAINT "PK_orders" PRIMARY KEY ("Id")
);

-- The caller reference is a natural unique business key (ADR-0002). This is the
-- backstop that makes AC-04b true: the second concurrent insert is refused by
-- the database, not by the validator.
CREATE UNIQUE INDEX IF NOT EXISTS "IX_orders_Reference"
    ON orders.orders ("Reference");

-- No DEFAULT on either new column. The sample's table is gone, so there are no
-- existing rows to backfill, and every row is written by the application, which
-- always supplies both. A DEFAULT here would be a value nothing uses.
--
-- No DDL for the concurrency token. xmin is a PostgreSQL system column that the
-- server already maintains on every row; EF maps it with
-- Property<uint>("xmin").IsRowVersion() (ADR-0003). It is named here so a reader does not
-- go looking for the column this migration forgot to add.
