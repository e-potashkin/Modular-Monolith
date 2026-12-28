---
paths:
  - "**/*Infrastructure*/**"
  - "**/Migrations/**"
  - "**/*.sql"
---

# Database and EF Core (PostgreSQL)

## Topology

- One PostgreSQL database. **One schema per module**, and no shared one. The schema is the module name lower-cased, derived by `ModuleBase` — never written into a shared constants file.
- One `DbContext` per module, registered **scoped, never pooled**.
- Each context's migrations-history table lives in its own schema under EF Core's default name, so two contexts in one database track their migrations independently. This was measured, not assumed.
- **There is no multi-tenancy here.** The skeleton has no tenant registry, no per-request tenant and no per-tenant connection, by decision. Do not add tenant plumbing to a module; a service that needs it brings it as a package.

## Entity configuration

- One `IEntityTypeConfiguration<T>` per entity, in the module's `Persistence/` folder. Never inline mapping in `OnModelCreating` — it causes merge conflicts and cannot be tested on its own.
- Name the table explicitly with `ToTable(...)`. Left implicit, EF uses the CLR type name and you get `Order` where the design says `orders`.
- Table names are snake_case plural, column names PascalCase, matching `orders.order_lines`. That is EF Core's default with no naming convention configured, and the repository already works this way.
- Every string property gets `HasMaxLength(...)`. An unbounded `text` column is a deliberate decision.
- Map a value object of one value with `HasConversion(...)`, as `OrderConfiguration` maps `Quantity` and `ProductConfiguration` maps `ProductName`: the column keeps its plain type. Refuse a stored value that the value object refuses.
- Map a value object of several values with `OwnsOne(...)` and explicit `HasColumnName`; use `.ToJson()` only for genuinely nested, flexible data.
- A natural unique business key becomes a unique index or alternate key, enforced by the database rather than only by a validator.
- A configuration is unit-testable with no database: `new ModelBuilder()`, `Configure(...)`, then assert on the metadata. The generated module does exactly this.

## Write path

- Load through the repository, mutate through aggregate methods, save through the module's own `IUnitOfWork`, which extends the shared `IBaseUnitOfWork`. A module never registers `IBaseUnitOfWork` itself: with several modules in one process, only the last registration would win. Domain events dispatch after `SaveChanges`.
- One command, one `SaveChanges`, one transaction. No HTTP or broker call inside the transaction.
- Bulk changes may use `ExecuteUpdateAsync` / `ExecuteDeleteAsync`, but they bypass the change tracker and domain events — only for data with no domain behaviour.
- The context is scoped and stateless between requests. Never cache an entity on it or share it between command and query work.

## Concurrency

- **Two moves that race on one row are not detected.** The last write wins, and both raise their events. The example modules accept this by decision, because detecting it costs a mapping, an error and a handler branch in every module that copies them.
- A service where a lost move costs money must not copy that. Decide it for that aggregate, and record why.
- A rule that must hold however many callers race belongs in a database constraint.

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
- **Migrations must be backward compatible.** The pass stops if the first target fails and continues past a later failure, exiting non-zero either way — so between a failure and its fix the database can be part-migrated with one application version serving it. Expand first, contract later: add the column, backfill, switch the reads, and only then drop the old one.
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
