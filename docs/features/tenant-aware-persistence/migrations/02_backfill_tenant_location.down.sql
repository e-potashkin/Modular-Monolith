-- Reverses the backfill without dropping the column, so 01 remains the thing that removes it.
UPDATE admin.tenants
SET "Location" = NULL;
