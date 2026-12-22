-- example-modules-catalog-orders — staged migration 02 of 02
-- DESIGN ARTIFACT. Do not apply this file and do not copy it into a migrations
-- folder. It states the DDL that
--   dotnet ef migrations add InitialCreate --context OrdersDbContext
-- must produce after the two existing Orders migrations and the model snapshot
-- are deleted (ADR-0012) and OrderConfiguration maps the reworked aggregate.
--
-- One migration creates both tables, because the order and its lines are one
-- aggregate and ADR-0012 asks for one initial migration per module.
--
-- This file replaces the Orders schema; it does not migrate the old one. A
-- database built from the old migrations still holds orders.orders, so the
-- IF NOT EXISTS below would skip the table and leave the old columns. Drop and
-- re-create such a database (ADR-0012). No deployed database exists.
--
-- The ordinal 02 fixes no order between the modules. The two schemas share no
-- foreign key, and the migration pass applies both modules after the platform's
-- tables in the default order.

CREATE SCHEMA IF NOT EXISTS orders;

CREATE TABLE IF NOT EXISTS orders.orders (
    "Id"       uuid                     NOT NULL,
    "PlacedOn" timestamp with time zone NOT NULL,
    "Status"   integer                  NOT NULL,

    CONSTRAINT "PK_orders" PRIMARY KEY ("Id")
);

CREATE TABLE IF NOT EXISTS orders.order_lines (
    "OrderId"   uuid    NOT NULL,
    "ProductId" uuid    NOT NULL,
    "Quantity"  integer NOT NULL,
    "Price"     numeric NOT NULL,

    -- Composite key, OrderId first. AC-07 refuses one product on two lines, and
    -- this key makes the database hold that rule too. Leading with OrderId means
    -- the key also serves the foreign key below.
    CONSTRAINT "PK_order_lines" PRIMARY KEY ("OrderId", "ProductId"),

    -- Cascade, because the lines are an owned collection with no lifetime of
    -- their own. This is the one foreign key in the design, and it stays inside
    -- one schema.
    CONSTRAINT "FK_order_lines_orders_OrderId" FOREIGN KEY ("OrderId")
        REFERENCES orders.orders ("Id") ON DELETE CASCADE
);

-- The reaction loads the open orders that carry one product (AC-13, ADR-0010).
-- The primary key leads with OrderId and cannot serve a search by product.
-- ProductId has NO foreign key: the product lives in the catalog schema, and
-- rule 6 forbids a cross-schema foreign key.
CREATE INDEX IF NOT EXISTS "IX_order_lines_ProductId"
    ON orders.order_lines ("ProductId");

-- Gone from the previous design, on purpose: the "Reference" column and its
-- unique index (ADR-0006), the "FollowUpPending" column (ADR-0005), and the
-- xmin concurrency-token mapping (ADR-0007). The generated migration must hold
-- none of them — in particular no  xmin = table.Column<uint>(type: "xid", ...).
--
-- No CHECK on Quantity or Price, and no DEFAULT on any column. The validator
-- bounds the quantity (AC-07), the price comes from the Catalog's verdict, and
-- the application writes every column on insert.
