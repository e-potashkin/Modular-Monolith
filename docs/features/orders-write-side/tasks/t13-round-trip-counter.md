---
id: T13
title: "Count the database round trips an order command issues"
layer: "tests"
deps: ["T8"]
blocks: []
acs: ["AC-01"]
files_hint: ["src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "todo"
step: ""
---
# T13 — Count the database round trips an order command issues

## Place in the sequence

- **Blocked by:** T8 — the placement path it counts · **Blocks:** nothing · **Wave:** 5, beside T9 and T10.
- **Lane:** own lane in the integration test project.

## Why (user story)

> **As a** calling service
> **I want** to place an order with the lines it should contain
> **So that** the order is recorded and I receive the identifier I can act on afterwards
>
> — `spec.md §4, US-01, verbatim` · full text: [spec.md](../spec.md)

This task builds the measurement, not the behaviour: a counter that fails the build the moment a placement grows a third statement.

## Inlined context

> | Database round trips per order command | ≤ 2 | a test counting the statements one order command issues inside its own transaction — the check-before-execute read and the write. The commit, and any work a handler does after it, fall outside the budget. **It fails on a third statement** |
>
> — `spec.md §6, NFR table, verbatim` · full text: [spec.md](../spec.md)

> `spec.md` §6 names one NFR aspect "Database **round trips** per order command" while describing its measurement as counting **statements**; with order lines in their own table those differ. §10 QG-4 settles it on **round trips**. The number **2** is unchanged.
>
> — `sad.md §11, risk row, verbatim` · full text: [sad.md](../sad.md)

> The insert writes the order and its lines **in one batch** — one round trip, two statements.
>
> — `sad.md §6, flow 1, abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** This budget is why the unfinished-follow-up mark is optimistic. A pessimistic flag cleared after every successful placement would cost a third round trip and break this test.
>
> — `_audit/data-model-2026-11-28.md, decisions, abridged`

> **Hard rule:** There is no round-trip counter in the repository at present. A target whose measurement is never built is decoration, so building it is part of the work, not a later improvement.
>
> — `spec.md §6, preamble, abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes. The task observes the statements the placement path already issues against `orders` and `order_lines`.

— `data-model.md §Entities, abridged` · full text: [data-model.md](../data-model.md)

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-01 — US-01 — happy path

> **Given** an authenticated calling service
> **When** it places an order carrying at least one order line and a caller reference it has not
> used before
> **Then** the system records the order as placed, with its lines and the moment the system placed
> it, and returns the order's identifier to the calling service
>
> — `spec.md §5, AC-01, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add a counting interceptor or a Npgsql/EF diagnostic listener scoped to one command — `…Orders.IntegrationTests/`
- [ ] Count **round trips**, not statements, and say so in the test's name — the batch insert is one trip
- [ ] Exclude the commit and any post-commit handler work from the count, as the NFR states
- [ ] Assert `≤ 2` for a first placement and for a matching retry
- [ ] Make the assertion fail the build, not publish a figure

## Edge cases

| Case | Behaviour |
|---|---|
| A retry that finds the order on the read | One round trip, not two. Still inside the budget |
| A retry owing follow-up work | The re-save is a third trip. Decide explicitly whether AC-13b's retry is inside the budget and say so in the test — the NFR excludes post-commit handler work |
| Someone adds a lazy load | The count jumps and the build goes red, which is the point |
| The order grows more lines | The batch is still one trip. Counting statements instead would make the test grow with the data |

## Definition of Done

- [ ] A test counts round trips for one placement and asserts `≤ 2`
- [ ] The test fails if a third round trip is introduced, proved once by adding one by hand
- [ ] The counting mechanism measures round trips and the test name says so
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
