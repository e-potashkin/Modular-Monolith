-- example-modules-catalog-orders — staged migration 01 of 02, reverse
-- DESIGN ARTIFACT. States the Down() the generated EF migration must produce.
--
-- Dropping the table takes its primary key and its index with it, so neither is
-- dropped separately. The schema and its migrations-history table stay: EF's
-- EnsureSchema has no reverse, and AC-19 allows both to remain.

DROP TABLE IF EXISTS catalog.products;
