---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-11-28"
feature_size: "L"
ticket: "roadmap step 4 — orders-write-side"
---

# 0006 — Expose tracked and untracked queryables from the shared repository

- **Status:** Accepted
- **Date:** 2026-11-28
- **Deciders:** Eugene Potashkin, Tech Lead

## Context

The shared `IRepository<TAggregate>` exposes exactly three members today — `GetByIdAsync`, `Add`
and `Remove` — and there is no shared implementation behind it: each module writes its own class
over its own `DbContext`.

Three needs in this feature press on that interface at once. The retry-safe placement path needs a
lookup by the natural business key (ADR-0002), which `GetByIdAsync` cannot serve. The one query,
fetch-one-order, must project into a DTO rather than materialise the aggregate, because
`.claude/rules/performance.md` requires a read-only query to be untracked and projected before
materialising and forbids serialising an EF entity. And the command path needs the opposite — a
tracked load, so that mutating the aggregate and calling `SaveChangesAsync` works at all and the
domain-event dispatcher of ADR-0001 can find the aggregate in the `ChangeTracker`.

An established production service built on the same layering already answers all three the same
way, and this skeleton exists to teach the conventions that service uses.

## Decision drivers

- `.claude/rules/performance.md`: a read-only query is untracked; project before materialising;
  never return an EF entity from a query handler.
- ADR-0002 needs a predicate over the natural key on the write path.
- ADR-0001 needs the command path to load tracked, so the `ChangeTracker` holds the aggregate.
- Quality goal 2 — exemplarity: a module author arriving from an existing service built this way
  should find the same shape here, not a second style to learn.
- §2 Constraints: no new NuGet package; this is plain EF Core.

## Considered options

1. **`IRepository<T>` gains `GetQueryable()` (untracked) and `GetTrackingQueryable()` (tracked),
   with a shared generic `Repository<T>` implementing them.** A module declares an empty
   `IOrderRepository : IRepository<Order>` as its marker, and handlers compose LINQ themselves.
2. **A module-owned `IOrderRepository` with named finders** — `GetByCallerReferenceAsync` and so
   on — leaving the shared interface untouched, with the query handler taking the `DbContext`
   directly for its projection.

## Decision outcome

**Chosen: option 1.**

The deciding driver is exemplarity in its strongest form: the pattern is not invented here, it is
already carrying a production service built on this same layering, so the skeleton teaches
something known to survive contact with real use. It also answers the read path and the write path
with one seam instead of two, which matters for a module whose job is to be read: a handler that
reaches for the `DbContext` directly while its neighbour uses a repository looks inconsistent, and
the inconsistency is the first thing a module author copies.

Option 2 keeps the aggregate boundary hermetic — a named finder can only return whole aggregates,
so nothing can pull a fragment around the root — and it was genuinely attractive for that reason.
It loses because the interface then grows a method per use case, so the shared abstraction either
accumulates every module's queries or each module reimplements the base, and because the query
handler taking the `DbContext` directly introduces the second data-access style this decision
exists to avoid.

**The empty marker interface is kept.** `IOrderRepository` adds nothing today. It is there so that
the day the module does need a named method, it is added in one place without touching the shared
interface or every handler's constructor.

## Consequences

**Positive**
- One data-access seam for reads and writes; the tracked/untracked distinction is explicit at the
  call site, which is exactly where a reader needs to see it.
- The natural-key check of ADR-0002 and the projected read both become ordinary LINQ, with no
  interface change per use case.
- A shared generic `Repository<T>` means a new module writes a two-line repository class rather
  than reimplementing three methods.

**Negative**
- Returning `IQueryable` makes the repository a thin wrapper over EF, and the aggregate boundary
  becomes a convention again rather than something the type system holds: a handler *can* project
  a fragment of an order, or query order lines around the root. This is the real cost, it is
  accepted knowingly, and the architecture tests do not catch it.
- EF Core leaks into the Application layer through `IQueryable` and the `Microsoft.EntityFrameworkCore`
  using needed for `FirstOrDefaultAsync` / `AnyAsync`. The **Domain** layer stays clean, which is
  what the architecture test actually enforces, but the Application layer no longer could be moved
  to a different ORM without edits.
- A handler can now write an inefficient query with nothing in its way. `performance.md` is the
  only guard.

**Neutral**
- The marker interface is empty, which reads as ceremony until the first module-specific method
  arrives.

## Links

- Spec: [[../spec.md]] §5 AC-04, AC-08
- SAD: [[../sad.md]] §5, §8
- Related ADR: [[0001-dispatch-domain-events-from-a-savechanges-interceptor]], [[0002-key-retry-safety-on-a-unique-caller-reference]]

## Superseded in implementation, 2026-11-30

**The empty `IOrderRepository` marker was not built, and neither was `OrderRepository`.** The module
registers the shared `IRepository<Order>` directly.

The decision above kept the marker so that a first module-specific method would have a home that
did not touch the shared interface. `.claude/rules/csharp.md` has since written the opposite rule
down: "a module's repository is the shared `Repository<T>`. Register it directly; a named subclass
that adds no method is a type with nothing to say. Derive only to add one." A type kept for a method
nobody has written yet is exactly that.

What this ADR actually decided — that the shared repository exposes both a tracked and an untracked
queryable, rather than each module deriving its own to get one — stands and is what the module uses.
The marker was the part that did not survive contact with the rule.
