-- example-modules-catalog-orders — staged migration 02 of 02, reverse
-- DESIGN ARTIFACT. States the Down() the generated EF migration must produce.
--
-- The lines go first, because their foreign key points at orders.orders. Each
-- DROP TABLE takes the table's primary key, foreign key and indexes with it.
-- The schema and its migrations-history table stay (AC-19).

DROP TABLE IF EXISTS orders.order_lines;

DROP TABLE IF EXISTS orders.orders;
