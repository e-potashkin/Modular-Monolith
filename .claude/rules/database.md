---
paths:
  - "**/*Infrastructure*/**"
  - "**/Migrations/**"
  - "**/*.sql"
---

# Database and EF Core (PostgreSQL)

## Topology

- One PostgreSQL database. **One schema per module**, plus `core` for platform tables. The schema is the module name lower-cased, derived by `ModuleBase` — never written into a shared constants file.
- One `DbContext` per module, registered **scoped, never pooled**.
- Each context's migrations-history table lives in its own schema under EF Core's default name, so two contexts in one database track their migrations independently. This was measured, not assumed — see `docs/adr/0004-module-owned-migrations.md`.
- **There is no multi-tenancy here.** The skeleton has no tenant registry, no per-request tenant and no per-tenant connection, by decision (`docs/adr/0011-tenancy-is-not-part-of-the-skeleton.md`). Do not add tenant plumbing to a module; a service that needs it brings it as a package.

## Entity configuration

- One `IEntityTypeConfiguration<T>` per entity, in the module's `Persistence/` folder. Never inline mapping in `OnModelCreating` — it causes merge conflicts and cannot be tested on its own.
- Name the table explicitly with `ToTable(...)`. Left implicit, EF uses the CLR type name and you get `Order` where the design says `orders`.
- Table names are snake_case plural, column names PascalCase, matching `core.outbox_messages`. That is EF Core's default with no naming convention configured, and the repository already works this way.
- Every string property gets `HasMaxLength(...)`. An unbounded `text` column is a deliberate decision.
- Map a value object with `OwnsOne(...)` and explicit `HasColumnName`; use `.ToJson()` only for genuinely nested, flexible data.
- A natural unique business key becomes a unique index or alternate key, enforced by the database rather than only by a validator.
- A configuration is unit-testable with no database: `new ModelBuilder()`, `Configure(...)`, then assert on the metadata. The generated module does exactly this.

## Write path

- Load through the repository, mutate through aggregate methods, save through the module's `IUnitOfWork`. Domain events dispatch after `SaveChanges`.
- One command, one `SaveChanges`, one transaction. No HTTP or broker call inside the transaction.
  **One sanctioned exception:** a command that must record the outcome of post-commit domain-event
  handlers saves again, because the first save is what runs them. `PlaceOrderCommandHandler` is
  the worked example and the behaviour it serves is AC-13b. Three writes fall under it, and they
  do not all behave alike:
  - **Writing the mark** that follow-up work is owed. It uses `CancellationToken.None` — the first
    save is already committed, and a caller that disconnects must not be able to skip the record
    that work is owed. It is also the one write in the module that goes through
    `ExecuteUpdateAsync` rather than a named aggregate method: see the Concurrency section below
    for why it must carry no token, and the bullet above for why that is a sanctioned use.
  - **Re-entering the dispatcher** on a retry. This save writes no column at all; raising the event
    again and saving is the only way back into the post-commit handlers. It observes the request's
    token, because nothing is owed yet that losing it would lose.
  - **Clearing the mark** once the owed work succeeded. It observes the request's token too, and a
    concurrency failure there is answered rather than retried: the work is done, only the mark is
    stale, and a further retry clears it.
- Bulk changes may use `ExecuteUpdateAsync` / `ExecuteDeleteAsync`, but they bypass the change tracker and domain events — only for data with no domain behaviour.
- The context is scoped and stateless between requests. Never cache an entity on it or share it between command and query work.

## Concurrency

- For optimistic concurrency on PostgreSQL, map the system column `xmin` as a shadow property:
  `builder.Property<uint>("xmin").IsRowVersion();`. The provider treats `xmin` as a system column,
  so no migration creates it. `UseXminAsConcurrencyToken()` was the old spelling and **the pinned
  provider no longer has it** — it went after Npgsql.EntityFrameworkCore.PostgreSQL 8, and
  `Directory.Packages.props` pins 11. `OrderConfiguration` is the worked example.
- Handle `DbUpdateConcurrencyException`; never let it escape as an unmapped 500. **Whether to retry
  is the use case's decision, not a default.** The Orders module works both answers, so compare
  them rather than picking a habit:
  - **Ask first whether the write needs a token at all.** A token protects a change that could be
    invalidated by what a concurrent writer did. A write that asserts something no concurrent
    edit can make untrue has nothing to protect, and giving it a token invents a conflict and then
    needs a retry to survive it. The Orders module's unfinished-follow-up mark is that case: it
    records that work is owed, which stays true however the order moved, so
    `PlaceOrderCommandHandler` writes it with a targeted `ExecuteUpdateAsync` that carries no
    token and cannot raise `DbUpdateConcurrencyException`. This is the one place the module writes
    a column without a named aggregate method, because reaching the row through the tracker is
    what would attach the token.
  - **Retry** when the change is still correct against the row as it now is but the write does
    need a token — re-read fresh state and re-apply, bounded, and decide in advance what an
    exhausted budget answers. A retry that silently degrades into the failure it was added to
    prevent is worse than no retry.
  - **Do not retry** when the winner's change may have made the operation invalid. A state
    transition is that case: the Orders module returns `OrderChangedConcurrently` for the caller to
    decide afresh — see ADR-0003 under `docs/features/orders-write-side/adr/`.
  - In a background job a concurrency failure usually means another writer won — log and skip
    rather than error.

## Migrations

Add one for a module with the documented command:

```bash
dotnet ef migrations add <Name> \
  --project src/Modules/<Module>/ModularMonolith.Modules.<Module>.Infrastructure \
  --startup-project src/Host/ModularMonolith.Host \
  --context <Module>DbContext \
  --output-dir Persistence/Migrations
```

- A module owns its migrations. They live in the module's Infrastructure project, never in a central migrations project.
- Name it `<Verb><Entity><WhatChanged>`, with no ticket number.
- **Migrations must be backward compatible.** The pass stops if the first target fails and continues past a later failure, exiting non-zero either way — so between a failure and its fix the database can be part-migrated with one application version serving it. Expand first, contract later: add the column, backfill, switch the reads, and only then drop the old one. See `docs/adr/0006-migration-failure-policy.md`.
- Never drop or rename a column in the same release that stops writing it.
- Beware operations that rewrite a large table — a type change, a non-concurrent index build — they lock writes. Build an index on a hot table concurrently, with custom migration SQL.
- After editing a configuration, regenerate and check the diff is the one you expected. The migration must match the model.

## Query hygiene and indexing

- Never `SELECT *`, and never materialise a whole entity when the query needs three columns. Project.
- Composite index column order follows predicate usage: equality before range.
- Index the foreign keys used in joins. Do not index everything — each index taxes every write.
- A partial index (`HasFilter(...)`) suits a query that always filters on a constant.
- "Rows scanned versus rows returned" is the index-health metric worth watching.
- Diagnose a slow query rather than guessing: find it by total execution time, then `EXPLAIN (ANALYZE, BUFFERS)`. A sequential scan with a high "rows removed by filter" means a missing index. `EXPLAIN ANALYZE` *executes* the statement — wrap a destructive experiment in `BEGIN … ROLLBACK`.
