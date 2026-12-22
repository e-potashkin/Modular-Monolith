---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
---

# Data model — example-modules-catalog-orders

> **Upstream:** [spec](./spec.md) · [SAD](./sad.md) · [ADRs](./adr/) · [glossary](./CONTEXT.md)
> **Mode:** greenfield for the Catalog, replacement for Orders. The Catalog module does not exist
> yet, so its first migration creates its only table. The Orders module has two migrations today;
> ADR-0012 deletes both and creates one initial migration in their place, because no deployed
> database exists.

> **This repository has no raw-SQL migration tree.** Migrations are EF Core migrations, owned by
> the module and generated with `dotnet ef migrations add` (`AGENTS.md`,
> `.claude/rules/database.md`). The staged `.up.sql` and `.down.sql` files under `./migrations/`
> are a **design artifact**. They state the DDL that each generated migration must produce.
> `implement` does **not** copy them into a migrations folder. It writes the entity
> configurations, runs `dotnet ef migrations add`, and compares the generated migration with
> these files. `orders-write-side` set this precedent; see `_audit/` for the promote-time steps.

## ER diagram

```mermaid
erDiagram
    products {
        uuid Id PK
        varchar Name
        numeric Price
        integer Status
    }
    orders ||--|{ order_lines : owns
    orders {
        uuid Id PK
        timestamptz PlacedOn
        integer Status
    }
    order_lines {
        uuid OrderId PK "FK to orders.Id, cascade delete"
        uuid ProductId PK "product identifier, no foreign key"
        integer Quantity
        numeric Price "price snapshot"
    }
```

The diagram draws no line between `products` and `order_lines` on purpose. The two tables live in
different schemas, and rule 6 of `AGENTS.md` forbids a cross-schema foreign key.
`order_lines.ProductId` holds a product identifier that the Catalog confirmed through its service
contract when the order was placed (ADR-0001). The database does not check it.

`order_lines` is an **owned collection**. It has no `DbSet`, no load path of its own and no
lifetime outside its order.

## Entities

Two aggregate roots, one in each schema:

| Aggregate root | Schema | Owns |
|---|---|---|
| `Product` | `catalog` | nothing |
| `Order` | `orders` | its order lines |

### `catalog.products` — new

Aggregate root of the Catalog module. The Catalog's initial migration creates every column.

| Column | Type | Constraints | Notes |
|---|---|---|---|
| `Id` | `uuid` | PK, app-generated (GUID v7) | `Guid.CreateVersion7()`, never database-generated |
| `Name` | `character varying(200)` | NOT NULL | 200 is the bound of AC-02. **Not unique**: AC-01 accepts a name that another product carries |
| `Price` | `numeric` | NOT NULL | No precision and no scale, because the spec sets no largest price and no rule on decimal places (§1). This is the provider's default mapping for `decimal`. The validator refuses a negative price (AC-02) |
| `Status` | `integer` | NOT NULL | The product status: `0` active, `1` discontinued. EF Core's default enum mapping, as `orders.Status` uses |

**Aggregate root:** root.
**Access patterns:**
- read one product by `Id`, untracked — "Browse the catalog", part 1 → `PK_products`.
- load one product by `Id`, tracked — critical flow 2 (discontinue) → `PK_products`.
- read several products by a set of `Id` values, untracked — critical flow 1, the service
  contract's batch read (ADR-0001) → `PK_products`.
- read one page ordered by `Name` and then `Id` — "Browse the catalog", part 2 →
  `IX_products_Name_Id`.
- count all products — "Browse the catalog", part 2 → no index. A count of a whole table reads
  every row whatever index exists.
- insert one product — "Add a product".

**Constraints:** PK on `Id`. No UNIQUE, no FK, no DEFAULT, no CHECK.
**No audit column.** No criterion shows when a product was added or discontinued, and the
sequence notes list four stored facts: identifier, name, price and product status.
**Not indexed, deliberately:** `Status`. The list holds active and discontinued products alike
(AC-05), so no flow filters on it.

### `orders.orders` — replaced

Aggregate root of the Orders module. The Orders initial migration creates every column.

| Column | Type | Constraints | Notes |
|---|---|---|---|
| `Id` | `uuid` | PK, app-generated (GUID v7) | `Guid.CreateVersion7()`, never database-generated |
| `PlacedOn` | `timestamp with time zone` | NOT NULL | The system's own moment. AC-12 shows it |
| `Status` | `integer` | NOT NULL | The order lifecycle: `0` placed, `1` confirmed, `2` cancelled. Unchanged from today |

**Removed from today's table:**

| Column | Why it goes |
|---|---|
| `Reference` and its unique index `IX_orders_Reference` | The caller reference is deleted (ADR-0006) |
| `FollowUpPending` | The follow-up machinery is deleted (ADR-0005) |
| the `xmin` concurrency-token mapping | The concurrency token is deleted (ADR-0007). `xmin` stays a PostgreSQL system column on every row; the model no longer maps it |

**Aggregate root:** root.
**Access patterns:**
- load one order by `Id`, tracked, with its lines — "Confirm or cancel an order" → `PK_orders`.
- read one order by `Id`, untracked, with its lines — "Read an order back" → `PK_orders`.
- load the open orders that carry one product, tracked, with their lines — the reaction →
  `IX_order_lines_ProductId` finds the lines, `PK_orders` reaches each order, and the read
  filters `Status` on those few rows.
- insert one order with its lines — critical flow 1.

**Constraints:** PK on `Id`. No UNIQUE, no DEFAULT, no CHECK.
**Not indexed, deliberately:** `Status`. The reaction starts from the product, which selects far
fewer rows than "every open order". An index on `Status` would tax every placement, confirmation
and cancellation.

### `orders.order_lines` — replaced

Owned by `orders`. Nothing outside an order refers to a line.

| Column | Type | Constraints | Notes |
|---|---|---|---|
| `OrderId` | `uuid` | PK (first), FK → `orders.orders(Id)` ON DELETE CASCADE | The owning order |
| `ProductId` | `uuid` | PK (second) | The product identifier. **No foreign key**: the product lives in another schema (rule 6) |
| `Quantity` | `integer` | NOT NULL | AC-07 bounds it to 1…10,000 in the validator |
| `Price` | `numeric` | NOT NULL | **New.** The price snapshot (ADR-0011): the product's price, copied from the service contract's verdict at placement. Same type as `catalog.products.Price`, so the copy loses nothing |

**Aggregate root:** `orders.orders`.
**Primary key:** composite `(OrderId, ProductId)`, unchanged. AC-07 refuses one product on two
lines, and this key makes the database hold that rule too. The key leads with `OrderId`, so it
also serves the foreign key.
**Access patterns:**
- load the lines of an order with the order → `PK_order_lines`.
- find the lines that carry one product — the reaction → `IX_order_lines_ProductId`.

## Indexes

| Index | Table | Columns | Unique | Query it serves |
|---|---|---|---|---|
| `PK_products` | `catalog.products` | `Id` | yes | Read or load one product by identifier ("Browse the catalog" part 1, critical flow 2); read a set of products by identifier (critical flow 1, the service contract) |
| `IX_products_Name_Id` | `catalog.products` | `Name`, `Id` | no | Read one page ordered by name and then by product identifier ("Browse the catalog" part 2, AC-05). The index holds the rows in the order the list asks for, so the page read sorts nothing |
| `PK_orders` | `orders.orders` | `Id` | yes | Load or read one order by identifier ("Confirm or cancel an order", "Read an order back") |
| `PK_order_lines` | `orders.order_lines` | `OrderId`, `ProductId` | yes | Load the lines of an order with the order. It is also the foreign-key index |
| `IX_order_lines_ProductId` | `orders.order_lines` | `ProductId` | no | Load the open orders that carry one product (the reaction, AC-13, ADR-0010). `PK_order_lines` leads with `OrderId` and cannot serve a search by product |

Two indexes are new decisions; the three primary keys follow from the model.

- `IX_products_Name_Id` matches the list's order exactly. The list still skips rows by page
  number, so a late page reads every earlier index entry (ADR-0015 accepts this at 10,000
  products).
- `IX_order_lines_ProductId` closes the SAD §11 risk row "`data-model` decides the index for the
  read". It is **not** a foreign-key index, because `ProductId` has no foreign key.

No other index is proposed. No flow in `sad.md` §6 queries any other column.

## Test fixtures

Not in migrations. The repository builds fixtures in test code, with Testcontainers for the
database and Respawn between tests (`AGENTS.md`).

- `ProductFixtures.Active(name, price)` — one active product.
- `ProductFixtures.Discontinued(name, price)` — one product moved to discontinued through its
  transition method.
- `ProductFixtures.Many(count)` — `count` active products with generated names, for the list
  tests and the 10,000-product latency measurement (`spec.md` §6).
- `OrderFixtures.Placed(lines)` — one open order with the given lines, each with a price.
- `OrderFixtures.Confirmed(lines)` and `OrderFixtures.Cancelled(lines)` — one order moved through
  its transition method, for AC-10 and AC-13.
- Product names are neutral strings such as `Product 0001`. Identifiers are fresh GUID v7 values.
- **No personal data anywhere.** Neither module stores a name of a person, an address, a contact
  detail or a caller identity (`spec.md` §6.1).

## Seeds

**None.** The feature needs no bootstrap row and no lookup table. `Status` is an enum in code in
both modules, not a lookup table.
