CREATE UNIQUE INDEX IF NOT EXISTS "IX_tenants_ConnectionString"
    ON admin.tenants ("ConnectionString");

DROP INDEX IF EXISTS admin."IX_tenants_Location";

ALTER TABLE admin.tenants
    ALTER COLUMN "Location" DROP NOT NULL;
