-- Backfill. Derives the normalised location from each row's existing connection string.
-- Host and database are lowercased; an absent port means the provider default of 5432.
UPDATE admin.tenants
SET "Location" =
        lower(coalesce(substring("ConnectionString" from '(?i)(?:^|;)\s*Host\s*=\s*([^;]*)'), ''))
        || ':' ||
        btrim(coalesce(substring("ConnectionString" from '(?i)(?:^|;)\s*Port\s*=\s*([^;]*)'), '5432'))
        || '/' ||
        lower(coalesce(substring("ConnectionString" from '(?i)(?:^|;)\s*Database\s*=\s*([^;]*)'), ''))
WHERE "Location" IS NULL;

-- Refuse to proceed on a row whose connection string did not yield a host and a database.
-- Letting such a row through would put an empty or half-formed value under a unique index,
-- which is worse than failing here: two malformed rows would collide and look like a real
-- duplicate, or one would silently occupy the key.
DO $$
DECLARE
    malformed integer;
BEGIN
    SELECT count(*) INTO malformed
    FROM admin.tenants
    WHERE "Location" IS NULL
       OR "Location" LIKE ':%'
       OR "Location" LIKE '%/';

    IF malformed > 0 THEN
        RAISE EXCEPTION
            'Backfill could not derive a location for % tenant row(s). Fix those rows'' connection strings, then run this again.',
            malformed;
    END IF;
END
$$;
