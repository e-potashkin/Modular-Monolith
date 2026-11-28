---
id: T6
title: "Map the order lines as an owned collection and add their migration"
layer: "migration"
deps: ["T5"]
blocks: ["T8"]
acs: ["AC-02b", "AC-14"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence", "docs/features/orders-write-side/migrations/02_create_order_lines.up.sql", "docs/features/orders-write-side/migrations/02_create_order_lines.down.sql"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---
# T6 — Map the order lines as an owned collection and add their migration

## Place in the sequence

- **Blocked by:** T5 — lifecycle columns and migration · **Blocks:** T8 — Place an order · **Wave:** 3.
- **Lane:** shares `OrderConfiguration.cs` with T5 and is `layer: migration` — serialized behind it. The ordinal order matters: the lines reference the orders table T5 leaves intact.

## Why (user story)

> **As an** operator
> **I want** the Orders module's own migrations to travel with the module and run in the migration
> pass
> **So that** deploying the service needs no knowledge of which modules exist
>
> — `spec.md §4, US-07, verbatim` · full text: [spec.md](../spec.md)

This task adds the module's third migration: the `order_lines` table, keyed so the database itself holds the one-line-per-product rule.

## Inlined context

> **ADR-0004 decision:** map order lines as an owned collection (`OwnsMany` into an `order_lines` table). No `DbSet`, no independent load path; EF loads the lines with the order and the lines' lifetime is bound to it. With an owned collection there is no way for another handler to load a line independently of its order — the type has no `DbSet`, so the code that would bypass the aggregate root cannot be written by accident.
>
> — `adr/0004-map-order-lines-as-an-owned-collection.md, decision, abridged`

> A JSON column was not considered: `database.md` reserves `.ToJson()` for genuinely nested, flexible data, and order lines are a flat, fixed-shape list that the database should be able to index and project.
>
> — `adr/0004…, decision outcome, verbatim`

> **Primary key:** composite `(OrderId, ProductId)`. AC-02b guarantees at most one line per product, so this key makes the database hold that rule rather than the validator alone. Leading with `OrderId` means the key also serves the foreign key, so `order_lines` needs no second index.
>
> — `data-model.md §Entities, table order_lines, verbatim` · full text: [data-model.md](../data-model.md)

> **Hard rule:** No cross-schema foreign keys. Referential integrity between modules is the application's job.
>
> — `AGENTS.md, rule 6, verbatim`

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Column | Type | Constraints | Change |
|---|---|---|---|
| `order_lines.OrderId` | `uuid` | PK (first), FK → `orders.orders(Id)` ON DELETE CASCADE | added |
| `order_lines.ProductId` | `uuid` | PK (second) | added |
| `order_lines.Quantity` | `integer` | NOT NULL | added |

No `CHECK` on `Quantity` — the bound is the validator's (AC-02), and this repository uses no `CHECK` constraints.

**Staged pair:** `docs/features/orders-write-side/migrations/02_create_order_lines.up.sql` and `.down.sql`.

— `data-model.md §Entities, table order_lines, abridged` · full text: [data-model.md](../data-model.md)

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-02b — US-01 — error, one product named on two lines

> **Given** an authenticated calling service
> **When** it places an order naming the same product on more than one order line
> **Then** the system blocks the placement, records no order, and tells the calling service which
> product is repeated
>
> — `spec.md §5, AC-02b, verbatim` · full text: [spec.md](../spec.md)

### AC-14 — US-07 — the module's schema travels with the module

> **Given** an operator running the service's migration pass against a database the Orders module
> has never been applied to
> **When** the pass runs
> **Then** the Orders module's own tables are created in the module's own schema, the platform's
> tables are migrated before the module's, and the pass reports what it applied
>
> — `spec.md §5, AC-14, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Map the lines with `OwnsMany`, an explicit composite key `(OrderId, ProductId)` and explicit column names — `…Orders.Infrastructure/Persistence/OrderConfiguration.cs`
- [ ] Generate `CreateOrderLines` with the documented `dotnet ef migrations add` command
- [ ] Diff the generated migration against `02_create_order_lines.up.sql` / `.down.sql` and reconcile
- [ ] Assert in a configuration unit test that `order_lines` has no `DbSet` and no independent load path

## Edge cases

| Case | Behaviour |
|---|---|
| An order is deleted | Its lines go with it — the foreign key cascades, because the lines have no lifetime of their own |
| Two lines naming one product reach the database | The composite key refuses the insert. The validator refuses it first (T7), but the database holds the rule |
| A handler tries to query `OrderLine` directly | There is no `DbSet` to query. The model prevents it rather than a comment asking for it |
| The foreign key crosses a schema | It does not — both tables are in `orders`. Rule 6 forbids a cross-schema key |

## Definition of Done

- [ ] `order_lines` exists with the composite key and the cascading foreign key
- [ ] A configuration unit test asserts the owned mapping, the key and the column names
- [ ] The migration applies and reverts cleanly — `verify-migration.sh` passes over both module migrations in order
- [ ] An integration test round-trips an order with lines through the context and gets the same lines back
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
