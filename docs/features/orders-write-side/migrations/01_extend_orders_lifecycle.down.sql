-- orders-write-side — staged migration 01 of 02, reverse
-- DESIGN ARTIFACT. States the Down() the generated EF migration must produce.

DROP INDEX IF EXISTS orders."IX_orders_Reference";

ALTER TABLE orders.orders
    DROP COLUMN IF EXISTS "FollowUpPending";

ALTER TABLE orders.orders
    DROP COLUMN IF EXISTS "Status";
