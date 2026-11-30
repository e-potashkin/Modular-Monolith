---
id: T5
title: "Create the orders table and its unique caller reference, in the module's first migration"
layer: "migration"
deps: ["T3"]
blocks: ["T6", "T8"]
acs: ["AC-04b", "AC-14"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence", "docs/features/orders-write-side/migrations/01_create_orders.up.sql", "docs/features/orders-write-side/migrations/01_create_orders.down.sql"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---
# T5 — Create the orders table and its unique caller reference, in the module's first migration

## Place in the sequence

- **Blocked by:** T3 — Model the order aggregate · **Blocks:** T6 — order lines migration · T8 — Place an order · **Wave:** 2.
- **Lane:** shares `OrderConfiguration.cs` with T6 and is `layer: migration` — serialized ahead of T6 either way.

## Why (user story)

> **As an** operator
> **I want** the Orders module's own migrations to travel with the module and run in the migration
> pass
> **So that** deploying the service needs no knowledge of which modules exist
>
> — `spec.md §4, US-07, verbatim` · full text: [spec.md](../spec.md)

This task adds the module's **first** migration. The generator emits none — it cannot know the schema you are about to design — so this creates `orders.orders` outright, with the unique index that makes retry safety a database guarantee rather than a validator's hope.

## Inlined context

> **Promote-time instruction** — do not copy the staged SQL anywhere. Write `OrderConfiguration` to map the aggregate, the unique `Reference` index and the shadow concurrency property `Property<uint>("xmin").IsRowVersion()`, then run `dotnet ef migrations add InitialCreate --project src/Modules/Orders/…Infrastructure --startup-project src/Host/ModularMonolith.Host --context OrdersDbContext --output-dir Persistence/Migrations`, then **diff the generated migration against the staged SQL**. The module has no migration, so this is its first.
>
> — `_audit/data-model-2026-11-28.md, promote-time instruction, abridged`

> **ADR-0002 decision:** unique index on the caller reference as the backstop, plus check-before-execute. The guarantee lives in the database, not in the validator. The read is an optimisation for the common case; the index is what makes AC-04b true.
>
> — `adr/0002-key-retry-safety-on-a-unique-caller-reference.md, decision, abridged`

> **ADR-0003 decision:** optimistic concurrency with `xmin` as the token. No DDL — PostgreSQL maintains the system column; EF maps it as a shadow property with `Property<uint>("xmin").IsRowVersion()`. `UseXminAsConcurrencyToken()` was the old spelling and the pinned provider no longer has it.
>
> — `adr/0003-refuse-the-losing-transition-with-xmin.md, decision, abridged`

> **Hard rule:** Migrations must be backward compatible. Expand first, contract in a later release. Never drop or rename a column in the same release that stops writing it.
>
> — `AGENTS.md and .claude/rules/database.md, abridged`

That rule governs every migration **after** this one. This one creates a table on a database that has never held it, so there is nothing to be compatible with.

> **Hazard:** a database the sample was applied to still has `orders.orders` with the sample's three columns and its history row. This migration creates that table, so it will fail there. Drop the `orders` schema on any such database first — no deployment exists and the rows are sample rows.
>
> — `_audit/data-model-2026-11-28.md, hazards, abridged`

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Column | Type | Constraints | Change |
|---|---|---|---|
| `orders.Id` | `uuid` | PK, app-generated GUID v7 | created |
| `orders.Reference` | `varchar(64)` | NOT NULL, **UNIQUE** | created |
| `orders.PlacedOn` | `timestamptz` | NOT NULL | created |
| `orders.Status` | `integer` | NOT NULL | created |
| `orders.FollowUpPending` | `boolean` | NOT NULL | created |
| `orders.xmin` | `xid` | system column | mapped, no DDL |

No database `DEFAULT` on any column: the table is created empty, so there is nothing to backfill, and the application writes every column on insert.

**Staged pair:** `docs/features/orders-write-side/migrations/01_create_orders.up.sql` and `.down.sql` — the DDL the generated EF migration must produce.

— `data-model.md §Entities, table orders, abridged` · full text: [data-model.md](../data-model.md)

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-04b — US-02 — concurrent retries still yield one order

> **Given** a calling service whose first attempt has not yet completed
> **When** a second attempt carrying the same caller reference arrives at the same time
> *(Amended at the `review` gate, 2026-11-30: both attempts return the same identifier, reporting success unless the storing attempt has already recorded unfinished follow-up work. The text below is the pre-amendment quote.)*
> **Then** exactly one order exists for that reference afterwards, and both attempts report success
> and return the same identifier
>
> — `spec.md §5, AC-04b, verbatim` · full text: [spec.md](../spec.md)

### AC-14 — US-07 — the module's schema travels with the module

> **Given** an operator running the service's migration pass against a database the Orders module
> has never been applied to
> **When** the pass runs
> **Then** the Orders module's own tables are created in the module's own schema, the platform's
> tables are migrated before the module's, and the pass reports what it applied
>
> — `spec.md §5, AC-14, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Map the table, its key, every column and `Property<uint>("xmin").IsRowVersion()` — `…Orders.Infrastructure/Persistence/OrderConfiguration.cs`
- [ ] Add the unique index on `Reference` — same file
- [ ] Generate `InitialCreate` with the documented `dotnet ef migrations add` command
- [ ] Diff the generated migration against `01_create_orders.up.sql` / `.down.sql` and reconcile any difference
- [ ] Unit-test the configuration with `new ModelBuilder()` and no database, as the generated module already does

## Edge cases

| Case | Behaviour |
|---|---|
| A database the sample was applied to, which still has the table | The migration fails loudly. Intended — drop the `orders` schema there first |
| An empty database | The schema and the table are created, which is the only case this migration is written for |
| A deployment on a database other than PostgreSQL | `xmin` does not exist and the concurrency guard is silently lost. Recorded as a §11 risk; the skeleton is PostgreSQL-bound on this point |
| The generated migration differs from the staged SQL | Stop and reconcile. The staged file is the reviewed design; a silent difference is the drift this staging exists to catch |

## Definition of Done

- [ ] `OrderConfiguration` maps the table, its columns, the unique index and the concurrency token, proved by a configuration unit test with no database
- [ ] The staged migration is promoted to a real EF migration in the module's own Infrastructure project
- [ ] The migration applies and reverts cleanly against a real server — `.template/module/verify/verify-migration.sh` passes
- [ ] The history table lands in the `orders` schema, not a shared one
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
