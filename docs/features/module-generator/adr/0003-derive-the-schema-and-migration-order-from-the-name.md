---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-11-27"
feature_size: "M"
ticket: ""
---

# 0003 — Derive a module's schema and migration order from its name

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin

## Context

A module owns a schema and registers a migration target with an order number. Today the schema
names live as constants in a single `Schemas` class and the order is an argument the caller
chooses. Both are things a generator would have to write into files that every other module also
writes into, which is where mechanical edits collide and where two modules can disagree.

## Decision drivers

- §4's strategy: derive what would otherwise be coordinated, so creating a module changes as
  little as possible outside its own folder.
- The platform schema is the lower-cased word `core`. A schema derived from a PascalCase module
  name would be a quoted, case-sensitive identifier in PostgreSQL, which is a different spelling
  convention in the same database.
- `MigrationRunner` orders targets by their order number and then by name. The platform tables are
  at 0 and must come first; between modules, nothing depends on the order, because no module's
  migration references another module's schema.
- A number the generator cannot know is a number it should not invent.

## Considered options

1. **Keep both explicit** — the generator writes a constant into the shared schema class and picks
   an order number, so every module creation edits a shared file.
2. **Derive the schema, keep the order explicit** — removes one shared edit, leaves the generator
   inventing an order it has no basis for.
3. **Derive the schema and give every module the same default order** — the base class supplies
   both, and neither is written into a shared file.

## Decision outcome

**Chosen:** Option 3. The schema is the module's name lower-cased, matching how `core` is spelled,
and the migration order is a single default on the base class, with the platform tables ahead of
every module at 0.

Giving every module the same order is correct rather than merely convenient. Ordering between
modules would matter only if one module's migration depended on another's schema, and that is
already forbidden: no cross-schema foreign keys, and no module reads another module's tables. With
the dependency ruled out, the order between modules carries no meaning, and the runner's name
tie-break settles it deterministically.

A consequence is that two module names differing only in capitalisation collide, because they
produce one schema. The generator refuses such a name rather than letting the collision reach the
database.

## Consequences

**Positive**
- Creating a module writes nothing into a file another module also writes into.
- Schema spelling is uniform and lower-case throughout the database.
- There is no order to coordinate, so there is no order to get wrong.

**Negative**
- A module cannot choose a schema name that differs from its own name without overriding the base
  class, and nothing signposts that possibility except this ADR.
- Case-only name differences become illegal, which is a rule the author meets as a refusal rather
  than as documentation.
- If a future module ever did need to migrate after another, the order default would have to be
  overridden, and the reasoning above revisited.
