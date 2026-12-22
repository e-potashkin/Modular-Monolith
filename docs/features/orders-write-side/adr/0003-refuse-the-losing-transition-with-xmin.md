---
status: Superseded
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-11-28"
feature_size: "L"
ticket: "roadmap step 4 — orders-write-side"
---

# 0003 — Refuse the losing transition with xmin rather than retrying it

- **Status:** Superseded by [`example-modules-catalog-orders` ADR-0007](../../example-modules-catalog-orders/adr/0007-accept-racing-moves-without-a-concurrency-token.md) on 2026-12-22
- **Date:** 2026-11-28
- **Deciders:** Eugene Potashkin, Tech Lead

## Context

An order's lifecycle moves `placed → confirmed | cancelled`, and each move is guarded by a predicate
on the aggregate — `IsValidTransition(OrderStatus target)`. A guard the handler asks is only a rule while
nothing changes the order between the asking and the storing. `spec.md` AC-06b requires that when
one caller confirms an order and another cancels it at the same moment, exactly one takes effect
and the other is **told the order changed underneath it and must be read again**.

Nothing in this repository uses optimistic concurrency today: the scan found no `IsRowVersion`,
`xmin`, `RowVersion`, `ConcurrencyToken` or `IsConcurrencyToken` anywhere, and nothing catches
`DbUpdateConcurrencyException`. There is no in-repo precedent to copy.

There is also a direct conflict to settle. `.claude/rules/database.md` says to use
the `xmin` system column as the token **and** to "handle `DbUpdateConcurrencyException` with a bounded retry
that re-reads fresh state and re-applies". AC-06b says the loser is told to read again. Those are
different answers to the caller.

## Decision drivers

- Quality goal 1 — correctness under concurrency; `spec.md` §6 requires that of two transitions
  racing on one order exactly 1 takes effect, verified by a test that fails the build.
- `spec.md` AC-06b states what the loser is told, in words: the order changed and must be read
  again.
- `.claude/rules/database.md` names the `xmin` system column as the PostgreSQL shape, mapped as a
  shadow property with `builder.Property<uint>("xmin").IsRowVersion()`. `IsRowVersion()` on a real
  column is the SQL Server shape and does not apply here.
- §2 Constraints: no new NuGet package; `spec.md` §6 budgets p95 ≤ 200 ms on the write path.

## Considered options

1. **`xmin` as the token, no retry — the loser receives `Error.Conflict`.** `xmin` is a PostgreSQL
   system column that changes on every update of a row, so no schema column is added.
2. **An explicit `Version` column the aggregate increments, no retry.** Visible in the aggregate and
   in the table; portable to any database.
3. **`xmin` as the token, with the bounded retry `database.md` prescribes.** The handler re-reads the
   order and re-applies the transition.

## Decision outcome

**Chosen: option 1.** It satisfies AC-06b literally and adds nothing to the schema.

Option 3 is rejected because it answers the caller with the wrong thing. After the re-read the guard
predicate refuses anyway — a confirmed order cannot be cancelled — so the loser receives a lifecycle
error rather than "the order changed, read it again". That contradicts AC-06b, and a retry inside
the request also spends the p95 budget on work that is going to fail. Where `database.md` and the
spec disagree, the spec's criterion wins here. *(Corrected 2026-11-30: `database.md` no longer
prescribes a retry by default. It asks first whether the write needs a concurrency token at all,
and names this transition as its worked do-not-retry case, so the two no longer disagree and §11
records the deviation row closed.)*

Option 2 is the better *teaching* shape, because a module author sees the token in the aggregate and
in the table rather than in a configuration call. It was rejected because it deviates from
`database.md` twice instead of once, and because an aggregate that must remember to increment a
counter in every new transition method is a mechanism that can be silently switched off — the same
objection ADR-0001 makes against a per-module override.

## Consequences

**Positive**
- AC-06b holds exactly as written, with a deterministic test.
- No column is added, and no aggregate code has to remember anything.
- The concurrency guarantee covers every update of an order, including ones added later.

**Negative**
- `xmin` is PostgreSQL-specific. A service built from this skeleton on another database loses this
  mechanism, and the test that guards it goes with it.
- ~~The deviation from `.claude/rules/database.md` is now something a reader must be told about
  rather than something the rules file states.~~ *Resolved 2026-11-30:* the rules file was edited.
  It now names this transition as its worked do-not-retry case, so a reader comparing the two
  finds agreement rather than a deviation.
- A caller that decided from a reading taken long ago still wins when nothing raced, because
  nothing it sends says which version it decided about. `spec.md` AC-06b accepts this cost
  explicitly.

**Neutral**
- Confirming and cancelling carry the order's identifier and nothing else — the calling service
  never sees the version.

## Links

- Spec: [[../spec.md]] §5 AC-06, AC-06b; §6 NFR
- SAD: [[../sad.md]] §4, §11
- Related ADR: [[0002-key-retry-safety-on-a-unique-caller-reference]]

## Amended in implementation, 2026-11-30

Two things this ADR wrote down are no longer true as written, and neither changes the decision:

- **The API.** `UseXminAsConcurrencyToken()` went after
  Npgsql.EntityFrameworkCore.PostgreSQL 8, and `Directory.Packages.props` pins 11. The same token
  is mapped as a shadow property instead — `builder.Property<uint>("xmin").IsRowVersion()` — which
  produces the same model and the same DDL, which is none: the provider treats `xmin` as a system
  column. `.claude/rules/database.md` and `data-model.md` were corrected in the same change.
- **The rule this ADR argued against.** `database.md` said to handle
  `DbUpdateConcurrencyException` with a bounded retry; this ADR refused that for a transition,
  because the winner's change may have made the move invalid. That rule now says the choice belongs
  to the use case and names this ADR as the worked counter-example, so the two no longer disagree.
