---
status: Superseded
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-11-28"
feature_size: "L"
ticket: "roadmap step 4 — orders-write-side"
---

# 0002 — Key retry-safety on a unique caller reference, with the index as the race backstop

- **Status:** Superseded by [`example-modules-catalog-orders` ADR-0006](../../example-modules-catalog-orders/adr/0006-accept-duplicate-placement-without-a-caller-reference.md) on 2026-12-22
- **Date:** 2026-11-28
- **Deciders:** Eugene Potashkin, Tech Lead

## Context

A calling service that times out mid-request cannot tell whether its order was recorded. If it
retries and the retry creates a second order, the timeout has cost it a duplicate. `spec.md` AC-04
therefore requires a repeat carrying the same caller reference and the same contents to yield the
same order and report success, AC-04c requires a repeat carrying *different* contents to be refused,
and AC-04b requires both guarantees to hold when two attempts arrive at the same time.

The generated sample has no duplicate check at all and says so in its own comment. `IRepository<T>`
exposes `GetByIdAsync`, `Add` and `Remove` and nothing else, so no query seam for a natural key
exists yet — ADR-0006 adds it.

## Decision drivers

- Quality goal 1 — correctness under concurrency; `spec.md` §6 requires exactly one order per
  caller reference however many attempts arrive at once, verified by a test that fails the build.
- `spec.md` §6 also budgets **≤ 2 database round trips per order command**, and names them: the
  check-before-execute read and the write.
- `.claude/rules/system-design.md`: a command an external caller can retry must have a natural
  unique business key or check-before-execute.
- `.claude/rules/database.md`: a natural unique business key becomes a unique index or alternate
  key, enforced by the database rather than only by a validator.

## Considered options

1. **Unique index on `CallerReference` as the backstop, plus check-before-execute** — the handler
   reads by reference, then inserts; a unique violation means another attempt won the race, and the
   handler re-reads and answers as it would have on the found-on-read path.
2. **A PostgreSQL advisory transaction lock on a hash of the caller reference** — the second
   attempt waits, so by the time its check-before-execute read runs the order is there and no
   violation can occur.

## Decision outcome

**Chosen: option 1.** It is the shape `spec.md` §6 already names, and it keeps the happy path at
exactly two round trips. Option 2 produces simpler handler code — no error-code handling, no
savepoint — but it costs a **third** round trip on every command, which breaks a budget that fails
the build, and it serialises every request sharing a reference.

The guarantee lives in the database, not in the validator. The read is an optimisation for the
common case; the index is what makes AC-04b true.

**The violation must be caught at the right granularity.** PostgreSQL aborts the entire transaction
on any error, so the re-read cannot run on the same transaction that raised the violation. The
insert is therefore wrapped in a savepoint, or the re-read runs on a fresh context. This is written
down because a test that ignores it passes single-threaded and fails under load — the exact failure
AC-04b exists to catch.

## Consequences

**Positive**
- Exactly one order per caller reference, guaranteed by the database under any amount of
  concurrency.
- The happy path stays within the ≤ 2 round-trip budget.
- A module author sees the full pattern: a natural key in the model, a unique index in the
  configuration, a check-before-execute read, and the violation handled as a race rather than as an
  error to surface.

**Negative**
- The handler carries error-code handling for PostgreSQL `23505`, which couples it loosely to the
  provider. It is confined to one place in the module's infrastructure.
- The savepoint (or fresh context) around the insert is a subtlety a reader can miss, and missing it
  produces a bug visible only under concurrency.
- The uniqueness predicate lives in the handler as LINQ over `GetTrackingQueryable()` (ADR-0006) rather
  than behind a named repository method, so the natural key is visible at the call site and
  nowhere declared as the aggregate's key except in the entity configuration.

**Neutral**
- The reference is unique across *all* orders rather than per caller, because the module models no
  owner. Two callers minting the same reference therefore collide — recorded in `spec.md` §6.1 as a
  named consequence of that decision.

## Links

- Spec: [[../spec.md]] §5 AC-04, AC-04b, AC-04c; §6 NFR
- SAD: [[../sad.md]] §4
- Related ADR: [[0003-refuse-the-losing-transition-with-xmin]]

## Superseded in implementation

The read this ADR describes is **tracked**, not untracked. The retry that owes follow-up work
re-raises on the aggregate the comparison just read, and reading it untracked would cost a second
load and put the command over `spec.md` §6's round-trip budget. One tracking read serves both.
`.claude/rules/performance.md` records the exception to its own untracked-read rule, and
`sad.md` §8 carries the same.
