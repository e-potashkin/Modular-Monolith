-- orders-write-side — staged migration 01 of 02, reverse
-- DESIGN ARTIFACT. States the Down() the generated EF migration must produce.
--
-- Dropping the table takes its primary key and its unique index with it, so
-- neither is dropped separately. The schema is left standing: EF's EnsureSchema
-- has no reverse, and the module owns the schema rather than this migration.

DROP TABLE IF EXISTS orders.orders;
