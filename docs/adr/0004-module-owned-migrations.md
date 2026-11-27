---
status: Accepted
owner: "Eugene Potashkin"
reviewers: []
updated_at: "2026-11-27"
feature_size: "XL"
ticket: ""
---

# 0004 — Give each module its own schema and its own migrations

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin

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

Two mechanical details follow from the research and are binding:

- Each context gets a **distinct history table name as well as a distinct schema**, because the
  provider's history-table existence check has been reported to match the table in any schema.
- A shared entity mapped by more than one context is excluded from all but the owning context's
  migrations using `ExcludeFromMigrations`, which keeps it queryable from both.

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
- Whether two contexts' database-wide migration locks serialise or deadlock against one database
  is undocumented and must be settled by prototype before the runner is built.

## Links

- Idea brief: [[../idea-brief.md]]
- Architecture map: [[../architecture-map.md]]
- Related ADR: [[0003-database-per-tenant]], [[0002-modular-monolith-with-per-module-layers]]
