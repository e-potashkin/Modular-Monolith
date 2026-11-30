-- orders-write-side — staged migration 02 of 02
-- DESIGN ARTIFACT. States the DDL that
--   dotnet ef migrations add CreateOrderLines
-- must produce once OrderConfiguration maps the lines with OwnsMany (ADR-0004).
-- Do not apply this file.
--
-- Runs after 01, which creates orders.orders — the table the foreign key below
-- points at. Creating a new table breaks no running application version.

CREATE TABLE IF NOT EXISTS orders.order_lines (
    "OrderId"   uuid    NOT NULL,
    "ProductId" uuid    NOT NULL,
    "Quantity"  integer NOT NULL,

    -- Composite key, OrderId first. AC-02b guarantees at most one line per
    -- product, so the database holds that rule rather than the validator alone,
    -- and AC-04's product-to-quantity retry comparison matches on this key.
    -- Leading with OrderId means this key also serves the foreign key below, so
    -- order_lines needs no second index.
    CONSTRAINT "PK_order_lines" PRIMARY KEY ("OrderId", "ProductId"),

    -- Cascade, because the lines are an owned collection with no lifetime of
    -- their own (ADR-0004). This is the one foreign key in the design, and it
    -- stays inside one schema: rule 6 forbids a cross-schema foreign key, and
    -- this is not one.
    CONSTRAINT "FK_order_lines_orders_OrderId" FOREIGN KEY ("OrderId")
        REFERENCES orders.orders ("Id") ON DELETE CASCADE
);

-- No CHECK on Quantity. AC-02 bounds it to 1..10,000 in the FluentValidation
-- validator, and this repository uses no CHECK constraints anywhere. data-model
-- follows the repository rather than imposing a constraint style on it.
