-- Expand. Adds the column, nullable, so existing rows stay valid and running code is unaffected.
-- Nothing reads it yet; 02 fills it and 03 begins enforcing it.
ALTER TABLE admin.tenants
    ADD COLUMN IF NOT EXISTS "Location" character varying(512);

COMMENT ON COLUMN admin.tenants."Location" IS
    'Server, port and database name, lowercased and normalised. Carries no credentials, unlike "ConnectionString". Unique: two tenants may not share one database.';
