-- orders-write-side — staged migration 01 of 02
-- DESIGN ARTIFACT. This repository migrates with EF Core, module-owned
-- (AGENTS.md, .claude/rules/database.md). Do not apply this file and do not copy
-- it into a migrations folder. It states the DDL that
--   dotnet ef migrations add ExtendOrdersLifecycle
-- must produce once OrderConfiguration maps Status, FollowUpPending and the
-- unique Reference index. Review the generated migration against this file.
--
-- Backward compatible: both columns are added with a DEFAULT, so an application
-- version that does not yet write them keeps working. Nothing is dropped and
-- nothing is renamed.

ALTER TABLE orders.orders
    ADD COLUMN IF NOT EXISTS "Status" integer NOT NULL DEFAULT 0;

ALTER TABLE orders.orders
    ADD COLUMN IF NOT EXISTS "FollowUpPending" boolean NOT NULL DEFAULT false;

-- The caller reference becomes a natural unique business key (ADR-0002). This is
-- the backstop that makes AC-04b true: the second concurrent insert is refused by
-- the database, not by the validator.
--
-- WARNING, read before applying to a database the sample ran against: the sample
-- slice allowed two placements with one reference, and its own comment said so.
-- Any such database holds duplicate References and this statement will fail. That
-- is the intended direction to fail — the duplicates are sample data. Clear them,
-- or recreate the schema, before migrating.
CREATE UNIQUE INDEX IF NOT EXISTS "IX_orders_Reference"
    ON orders.orders ("Reference");

-- No DDL for the concurrency token. xmin is a PostgreSQL system column that the
-- server already maintains on every row; EF maps it with
-- UseXminAsConcurrencyToken() (ADR-0003). It is named here so a reader does not
-- go looking for the column this migration forgot to add.
