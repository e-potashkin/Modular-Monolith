---
status: Accepted
reviewers: ["Tech Lead"]
updated_at: "2026-11-28"
feature_size: "L"
---

# 0004 — Map order lines as an owned collection the order alone can reach

- **Status:** Accepted
- **Date:** 2026-11-28
- **Deciders:** Project owner, Tech Lead

## Context

An order owns at least one order line, each naming a product identifier and a quantity. This is the
feature's worked instance of the convention "child collections are exposed as
`IReadOnlyCollection<T>`; mutation goes through the root" — one of the five conventions
the module is meant to demonstrate. The generated sample has no child collection at all: `Order` holds a reference
string and a timestamp.

How the lines are stored is a storage-shape decision, and changing it after data exists means a
migration rather than a refactor.

## Decision drivers

- Quality goal 2 — exemplarity: the module is the reference a module author copies, and this is one
  of the five conventions it is answerable for.
- `.claude/rules/system-design.md`: child collections are exposed read-only and mutated through the
  root; construction goes through a static factory.
- `.claude/rules/database.md`: `.ToJson()` is for "genuinely nested, flexible data" — which a flat
  list of product-and-quantity pairs is not — and a value object is mapped with an owned type.
- An order holds at most one line per product, so the collection needs no identity of
  its own to be addressable.

## Considered options

1. **`OwnsMany` into an `order_lines` table.** No `DbSet`, no independent load path; EF loads the
   lines with the order automatically and the lines' lifetime is bound to it.
2. **A child entity with its own GUID key and a foreign key to the order,** reached through a
   navigation property and an explicit `Include`.

## Decision outcome

**Chosen: option 1.** It makes the model itself enforce what the convention merely asks for. With an
owned collection there is no way for another handler to load a line independently of its order and
change it — the type has no `DbSet`, so the code that would bypass the aggregate root cannot be
written by accident. Option 2 relies on every future author choosing not to do that, and no test
would catch it when one does. For a module whose whole purpose is to be copied, a rule the compiler
and the model hold is worth more than a rule a comment states.

Option 2's real advantage — a stable per-line identifier and a targeted update of one line instead
of a rewrite of the collection — buys nothing here, because an order's lines have no way
to change after placement. Nothing outside the order ever refers to a line.

A JSON column was not considered: `database.md` reserves `.ToJson()` for genuinely nested, flexible
data, and order lines are a flat, fixed-shape list that the database should be able to index and
project.

## Consequences

**Positive**
- The aggregate boundary is enforced by the model, not by convention alone.
- The lines load with the order with no `Include`, so a reader cannot forget one and get a silently
  empty collection.
- The lines are ordinary rows: indexable, projectable, and readable by whatever a later stock projection builds.

**Negative**
- EF rewrites the whole owned collection when it changes rather than updating one row. Harmless
  here, because lines never change after placement — but it is a trap for anyone who later makes
  them mutable.
- Writing an order becomes two INSERT statements rather than one. EF batches them into a single
  round trip, so the budget of 2 is met as *round trips*; the measurement counts
  round trips, so the number 2 stays as written.

**Neutral**
- An order line has no identifier of its own. Should a later feature need to reference one from
  outside, this decision is revisited and the lines become an entity — a migration that adds a key
  column, not a reshape.

## Links

- Related ADR: [ADR-0005](./0005-carry-order-lines-on-order-placed-only.md)
