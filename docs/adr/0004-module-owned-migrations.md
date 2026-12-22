---
status: Accepted
owner: "Eugene Potashkin"
reviewers: []
updated_at: "2026-12-22"
feature_size: "XL"
ticket: ""
---

# 0004 — Give each module its own schema and its own migrations

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin
- **Amended:** 2026-12-22. The `core` schema is gone, because it held no table. A database now has
  one schema per module and nothing else. The rest of this record still holds.

## Context

A central migrations project that references every module's assemblies makes no module
self-contained: two engineers working on different modules still collide in one migrations folder,
and deleting a module leaves its tables behind. This skeleton moves migrations into the modules.

## Decision drivers

- A module should be addable and removable as one folder.
- Parallel work on separate modules should not produce merge conflicts in a shared folder.
- The boundary should be enforceable, not merely documented.

## Considered options

1. **Schema per module, migrations in the module, plus a `core` schema for platform tables.**
2. **Shared schema with module name prefixes**, migrations still per module.
3. **Database per module**, on top of the per-tenant split.

## Decision outcome

**Chosen: Option 1.** EF Core supports it directly: `dotnet ef migrations add` targets a context
with `--context`, migrations default to the context's own assembly, and the provider accepts a
per-context migrations history table and schema. The shared-schema option leaves the boundary as a
naming convention that nothing enforces. Database per module was rejected on arithmetic — combined
with database per tenant it multiplies out to tenants times modules databases to provision,
migrate, back up and monitor, and it removes any transaction spanning modules.

Two mechanical details follow:

- Each context's migrations-history table lives **in its own schema**, under EF Core's default
  name. An earlier draft of this record required a distinct table *name* as well, on the strength
  of a reported provider issue where the history-table existence check matched the table in any
  schema. **That was tested and did not reproduce** — see Evidence below — so the extra convention
  was dropped rather than kept as folklore.
- A shared entity mapped by more than one context is excluded from all but the owning context's
  migrations using `ExcludeFromMigrations`, which keeps it queryable from both.

## Evidence

A throwaway probe ran two contexts against one PostgreSQL database, on EF Core 11.0.0 and the
PostgreSQL provider 11.0.0, with schemas `probe_a` and `probe_b`:

| Experiment | History table name | Mode | Result |
|---|---|---|---|
| 1 | distinct per schema | sequential | correct — each schema got its own history table and its own migration row |
| 2 | **same name**, different schemas | sequential | **correct** — no collision; each schema tracked only its own migration |
| 3 | distinct per schema | **concurrent** | correct, both contexts overlapped fully, no deadlock |
| 4 | same name, different schemas | **concurrent** | correct, no deadlock |

Experiment 2 is the one that matters: it is the exact case the distinct-name rule was meant to
guard against, and it behaved correctly. Experiments 3 and 4 ran three times each with identical
start and end timestamps for both contexts, so they overlapped rather than serialising.

**Limits.** The migrations were trivial, so this says nothing about whether the migration lock
serialises under long-running work — only that concurrent application does not deadlock or
corrupt. The skeleton's runner applies contexts sequentially anyway.

## Consequences

**Positive**
- A module travels with its schema and its migrations; deleting the folder and the schema removes
  it cleanly.
- Two modules can never emit a migration for the same table.

**Negative**
- No cross-schema foreign keys, so referential integrity between modules becomes the application's
  responsibility.
- Data another module owns must be reached through a contract or an integration event, which is
  more code than a join.
- Each module ships a design-time context factory — one more file per module.

**Neutral**
- Concurrent migration of two contexts against one database was measured as safe (see Evidence),
  though the runner applies them sequentially regardless.

## Links

- Idea brief: [[../idea-brief.md]]
- Architecture map: [[../architecture-map.md]]
- Related ADR: [[0003-database-per-tenant]], [[0002-modular-monolith-with-per-module-layers]]
