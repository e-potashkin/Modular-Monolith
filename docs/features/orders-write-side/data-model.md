---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-11-28"
feature_size: "L"
---

# Data model — orders-write-side

> **Upstream:** [spec](./spec.md) · [SAD](./sad.md) · [ADRs](./adr/) · [glossary](./CONTEXT.md)
> **Mode:** greenfield within an existing schema. The Orders module owns the `orders` schema and
> **has no migration**: the module generator stopped emitting one, because it cannot know the
> schema a module's author is about to design. This feature's first migration is therefore the
> module's first migration, and it creates the table rather than altering one.
>
> This reverses the "delta on top of the sample's `InitialCreate`" decision taken on 2026-11-28.
> The sample's migration was deleted with the sample; there is nothing left to extend.

> **This repository has no raw-SQL migration tree.** Migrations are EF Core migrations, owned by the
> module, generated with `dotnet ef migrations add` (`AGENTS.md`, `.claude/rules/database.md`). The
> staged `.up.sql` / `.down.sql` files under `./migrations/` are therefore a **design artifact**:
> they state the DDL the generated migration must produce, so it can be reviewed before any code
> exists. `implement` does **not** copy them into a migrations folder — it writes the entity
> configurations and runs `dotnet ef migrations add`, then checks the generated migration against
> these files. See `_audit/` for the promote-time instruction.

## ER diagram

```mermaid
erDiagram
    orders ||--|{ order_lines : owns
    orders {
        uuid Id PK
        varchar Reference UK
        timestamptz PlacedOn
        integer Status
        boolean FollowUpPending
        xid xmin "system column, concurrency token"
    }
    order_lines {
        uuid OrderId PK "FK to orders.Id, cascade delete"
        uuid ProductId PK "never resolved, AC-11"
        integer Quantity
    }
```

`order_lines` is an **owned collection** (ADR-0004): it has no `DbSet`, no independent load path and
no lifetime of its own. The diagram draws it as a table because that is what the database holds; the
model gives it no identity outside its order.

## Entities

### `orders.orders` — new

Aggregate root. Every column below is created by this feature's first migration.

| Column | Type | Constraints | Notes |
|---|---|---|---|
| `Id` | `uuid` | PK, app-generated (GUID v7) | `Guid.CreateVersion7()`, never database-generated |
| `Reference` | `character varying(64)` | NOT NULL, **UNIQUE** | The caller reference. 64 is AC-02's bound. The unique index is what makes AC-04b true (ADR-0002) |
| `PlacedOn` | `timestamp with time zone` | NOT NULL | The system's own moment, never the caller's (AC-01) |
| `Status` | `integer` | NOT NULL | `0` placed, `1` confirmed, `2` cancelled. EF Core's default enum mapping; the repository has no enum precedent and no naming convention configured, so no conversion is added |
| `FollowUpPending` | `boolean` | NOT NULL | AC-13b's unfinished-follow-up fact. Written only when a handler fails after the commit, cleared when a retry's handlers succeed — the optimistic variant, chosen because the pessimistic one costs a third round trip on every successful placement and spec §6 budgets two |
| `xmin` | `xid` | system column | **no DDL.** PostgreSQL maintains it. EF maps it as a shadow property, `Property<uint>("xmin").IsRowVersion()` (ADR-0003); `UseXminAsConcurrencyToken()` was the old spelling and the pinned provider no longer has it; it is the token AC-06b's race turns on and the module never exposes it |

Neither `Status` nor `FollowUpPending` carries a database `DEFAULT`. The table is created empty, so
there are no rows to backfill, and the application writes both on every insert. The earlier design
gave them defaults only because they were being added to a table that already held rows.

**Access patterns:**
- read one order by `Id`, tracked — flows 4 and 5 → served by `PK_orders`.
- read one order by `Id`, untracked and projected — flow 6 → served by `PK_orders`.
- read one order by `Reference`, tracked — flow 1's check-before-execute, one read serving both the
  comparison and a retry's re-raise → index `IX_orders_Reference`.
- insert one order with its lines — flow 1 → the unique index is the race backstop.

**Constraints:** PK on `Id`; UNIQUE on `Reference`.
**Not indexed, deliberately:** `Status` and `FollowUpPending`. No flow queries on either — the read
and both transitions address an order by its identifier. An index here would tax every write and
serve nothing. Roadmap step 5's outbox may add a query over `FollowUpPending`; it indexes it then.

### `orders.order_lines` — new

Owned by `orders`. No aggregate of its own, and nothing outside an order ever refers to a line.

| Column | Type | Constraints | Notes |
|---|---|---|---|
| `OrderId` | `uuid` | PK (first), FK → `orders.orders(Id)` ON DELETE CASCADE | the owning order |
| `ProductId` | `uuid` | PK (second) | the product the calling service named. **Never resolved against anything** — AC-11; checking it would mean reading another module's tables, which rule 4 forbids |
| `Quantity` | `integer` | NOT NULL | AC-02 bounds it to 1…10,000 in the validator. No `CHECK` constraint: the repository uses none, and `data-model` follows the repository rather than imposing one |

**Aggregate root:** `orders.orders`.
**Primary key:** composite `(OrderId, ProductId)`. AC-02b guarantees at most one line per product,
so this key makes the database hold that rule rather than the validator alone, and it is the key
AC-04's product-to-quantity comparison matches on. Leading with `OrderId` means the key also serves
the foreign key, so `order_lines` needs no second index.
**Access patterns:** load an order's lines with the order (EF does this automatically for an owned
collection) → served by `PK_order_lines`.

## Indexes

| Index | Columns | Unique | Query it serves |
|---|---|---|---|
| `PK_orders` | `Id` | yes | Read one order by identifier — flows 4, 5, 6 (AC-05, AC-05b, AC-06, AC-07, AC-08, AC-09) |
| `IX_orders_Reference` | `Reference` | **yes** | Read by caller reference before inserting — flow 1 (AC-04, AC-04c). Being unique is also what makes AC-04b true: it is the backstop that refuses the second concurrent insert (ADR-0002) |
| `PK_order_lines` | `OrderId`, `ProductId` | yes | Load an order's lines with the order — flows 1 and 6. Doubles as the foreign-key index, so no separate one is created |

No other index is proposed. Each one taxes every write, and no flow in `sad.md §6` queries any
other column.

## Test fixtures

Not in migrations. The repository builds fixtures in test code, with Testcontainers for the
database and Respawn between tests (`AGENTS.md`).

- `OrderFixtures.Placed(reference, lines)` — an order in `placed`, with the lines given.
- `OrderFixtures.WithPendingFollowUp(reference)` — an order whose `FollowUpPending` is true, for
  AC-13b's retry path.
- Product identifiers are freshly minted GUID v7 values. They name no real product and are never
  resolved, so no fixture carries a recognisable identifier.
- **No personal data anywhere.** An order records no owner, no claim and no caller identity
  (spec §3), so there is nothing to anonymise and no seed carries a name, an address or an email.

## Seeds

**None.** The feature needs no bootstrap row and no lookup table. `Status` is an enum in code, not
a lookup table — adding one would be a table nothing joins to.
