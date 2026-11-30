---
id: T12
title: "Prove retry safety and lifecycle safety under concurrency"
layer: "tests"
deps: ["T8", "T9"]
blocks: []
acs: ["AC-04b", "AC-06b"]
files_hint: ["src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---
# T12 — Prove retry safety and lifecycle safety under concurrency

## Place in the sequence

- **Blocked by:** T8 — the placement path · T9 — the transitions · **Blocks:** nothing · **Wave:** 6, beside T11.
- **Lane:** own lane in the integration test project. These are the two deterministic NFR tests that **fail the build**.

## Why (user story)

> **As a** calling service
> **I want** a repeat of a placement I already sent to yield the same order and report success
> **So that** a timeout on my side costs me a duplicate order rather than nothing
>
> — `spec.md §4, US-02, verbatim` · full text: [spec.md](../spec.md)

This task is where retry safety stops being a claim. Both criteria are about what happens when two callers arrive at once, which no single-threaded test can show.

## Inlined context

> | Retry safety under concurrency | exactly one order per caller reference, however many attempts arrive at once | a test issuing concurrent identical placements and counting the stored rows |
> | Lifecycle safety under concurrency | of two transitions racing on one order, exactly 1 takes effect | a test confirming and cancelling one order at the same time and asserting the loser is refused |
>
> — `spec.md §6, NFR table, verbatim` · full text: [spec.md](../spec.md)

> A guard predicate the handler asks is only a rule while nothing changes the order between the asking and the storing. This criterion is what makes the guard true under load rather than only in a single-threaded test.
>
> — `spec.md §5, AC-06b rationale, verbatim` · full text: [spec.md](../spec.md)

> **The violation must be caught at the right granularity.** PostgreSQL aborts the entire transaction on any error, so the re-read cannot run on the same transaction that raised the violation. **A test that ignores this passes single-threaded and fails under load — the exact failure AC-04b exists to catch.**
>
> — `adr/0002-key-retry-safety-on-a-unique-caller-reference.md, decision outcome, verbatim`

> **Hard rule:** The module's integration tests start a container-backed database, and the suite must stay **≤ 3 minutes**. The concurrency tests are the expensive ones; they share one container and one Respawn reset rather than starting a database each.
>
> — `sad.md §11, risk row, verbatim` · full text: [sad.md](../sad.md)

> **Hard rule:** Target: every criterion in §5, verified by **deleting the rule and watching a test go red**. A criterion whose test stays green without its rule is not covered.
>
> — `spec.md §7, metrics, abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Column | Type | Constraints | Change |
|---|---|---|---|
| `orders.Reference` | `varchar(64)` | UNIQUE | the constraint under test — the race backstop |
| `orders.xmin` | `xid` | system column | the token under test — what decides the transition race |

— `data-model.md §Indexes, abridged` · full text: [data-model.md](../data-model.md)

## API contract

Internal — these tests drive the handlers, not the HTTP surface.

## Acceptance criteria

### AC-04b — US-02 — concurrent retries still yield one order

> **Given** a calling service whose first attempt has not yet completed
> **When** a second attempt carrying the same caller reference arrives at the same time
> *(Amended at the `review` gate, 2026-11-30: both attempts return the same identifier, reporting success unless the storing attempt has already recorded unfinished follow-up work. The text below is the pre-amendment quote.)*
> **Then** exactly one order exists for that reference afterwards, and both attempts report success
> and return the same identifier
>
> — `spec.md §5, AC-04b, verbatim` · full text: [spec.md](../spec.md)

### AC-06b — US-03 — domain invariant, two transitions racing on one order

> **Given** a placed order and two calling services
> **When** one confirms it and the other cancels it at the same time
> **Then** exactly one of the two takes effect, the other is told the order changed underneath it
> and must be read again, and the order ends in one of the two states rather than in both
>
> — `spec.md §5, AC-06b, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Write the concurrent-placement test: N simultaneous identical placements, assert exactly one row and one identifier returned to all — `…Orders.IntegrationTests/`
- [ ] Write the racing-transition test: confirm and cancel one order simultaneously, assert one succeeded, one got `Orders.OrderChangedConcurrently`, and the order is in exactly one final state
- [ ] Share one container and one Respawn reset across both, to hold the ≤ 3 minute budget
- [ ] Delete the unique index locally and confirm the first test goes red; restore it
- [ ] Delete `Property<uint>("xmin").IsRowVersion()` locally and confirm the second goes red; restore it

## Edge cases

| Case | Behaviour |
|---|---|
| The savepoint or fresh-context re-read is missing | The placement test fails under load even though a single-threaded run passes. This is precisely what it is for |
| Both transitions arrive so far apart that neither races | The test still passes, but it proves nothing. Drive them from one barrier so they genuinely overlap |
| The suite creeps past three minutes | Treat it as a failure of this task, not an acceptable cost. Engineers stop running a slow suite |

## Definition of Done

- [ ] Concurrent identical placements leave exactly one row, and every attempt receives the same identifier
- [ ] Racing confirm and cancel leave the order in exactly one of the two states, and the loser receives `Orders.OrderChangedConcurrently`
- [ ] Both tests fail when their rule is removed, proved once by hand
- [ ] Both fail the build when they fail — they are deterministic, not published-only
- [ ] The module's whole suite stays under three minutes
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
