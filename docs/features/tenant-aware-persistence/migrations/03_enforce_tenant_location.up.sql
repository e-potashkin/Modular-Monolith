-- Contract. Only now does the column become required and unique, and only now is the weaker
-- constraint removed.
ALTER TABLE admin.tenants
    ALTER COLUMN "Location" SET NOT NULL;

-- Deliberately NOT created concurrently. The concurrent form cannot run inside a transaction,
-- and this repository's migration tool wraps each migration in one. That trade is safe here
-- because admin.tenants holds one row per tenant - tens to hundreds - so the lock is brief.
-- Should this table ever grow by orders of magnitude, split this statement out and run it with
-- the transaction suppressed.
CREATE UNIQUE INDEX IF NOT EXISTS "IX_tenants_Location"
    ON admin.tenants ("Location");

-- The previous attempt at the same rule. It enforced uniqueness of the whole connection string,
-- which two tenants at one database can trivially differ in - by username, by casing, or by
-- stating the port explicitly rather than relying on the default.
DROP INDEX IF EXISTS admin."IX_tenants_ConnectionString";
