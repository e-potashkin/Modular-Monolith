-- orders-write-side — staged migration 02 of 02, reverse
-- DESIGN ARTIFACT. States the Down() the generated EF migration must produce.

DROP TABLE IF EXISTS orders.order_lines;
