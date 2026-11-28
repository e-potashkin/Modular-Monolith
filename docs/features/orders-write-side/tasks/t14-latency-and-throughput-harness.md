---
id: T14
title: "Measure placement and read latency, and placement throughput"
layer: "tests"
deps: ["T11"]
blocks: []
acs: ["AC-01", "AC-08"]
files_hint: ["src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---
# T14 — Measure placement and read latency, and placement throughput

## Place in the sequence

- **Blocked by:** T11 — the endpoints it drives · **Blocks:** nothing · **Wave:** 7, beside T16.
- **Lane:** own lane. Unlike T12 and T13 these **publish figures and do not fail the build**.

## Why (user story)

> **As a** calling service
> **I want** to place an order with the lines it should contain
> **So that** the order is recorded and I receive the identifier I can act on afterwards
>
> — `spec.md §4, US-01, verbatim` · full text: [spec.md](../spec.md)

This task builds the three measurements spec §6 requires but the repository does not have: two latency figures and one throughput figure.

## Inlined context

> | Latency p95, placing an order | ≤ 200 ms | the module's integration suite, against a container-backed database on the automated build's hardware; 20 warm-up requests, then 200 measured. The figure is published; a miss does not fail the build |
> | Latency p95, fetching one order | ≤ 100 ms | the same suite, the same hardware, the same 20 warm-up and 200 measured requests |
> | Throughput | ≥ 50 requests per second per instance for placing an order | a smoke test in the automated build: 10 seconds of warm-up, then 30 seconds measured at a fixed concurrency |
>
> — `spec.md §6, NFR table, verbatim` · full text: [spec.md](../spec.md)

> The latency and throughput measurements run on hardware this repository does not control, where a figure moves for reasons unrelated to the change under test. They publish their figures and do not fail the automated build; those targets are budgets a person reviews.
>
> — `spec.md §6, preamble, verbatim` · full text: [spec.md](../spec.md)

> **Hard rule:** There is no latency measurement and no throughput smoke test in the repository at present. Building each one is part of the work, not a later improvement.
>
> — `spec.md §6, preamble, abridged` · full text: [spec.md](../spec.md)

> **Hard rule:** The module's own tests must stay **≤ 3 minutes**. A 30-second throughput run plus two 220-request latency runs is a large share of that budget — keep it inside, or mark the throughput run so it does not run on every local invocation.
>
> — `sad.md §11, risk row, abridged` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

- Drives `POST /api/v1/orders` and `GET /api/v1/orders/{id}` as a caller would, through the HTTP surface T11 exposes.

— `contracts/openapi.yaml, operationIds placeOrder + getOrder, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-01 — US-01 — happy path

> **Given** an authenticated calling service
> **When** it places an order carrying at least one order line and a caller reference it has not
> used before
> **Then** the system records the order as placed, with its lines and the moment the system placed
> it, and returns the order's identifier to the calling service
>
> — `spec.md §5, AC-01, verbatim` · full text: [spec.md](../spec.md)

### AC-08 — US-04 — happy path, reading an order back

> **Given** an authenticated calling service and a recorded order
> **When** it fetches that order by its identifier
> **Then** the system returns the order's lines as product identifiers and quantities, its caller
> reference, its current lifecycle state, the moment the system placed it, and whether its
> follow-up work is still unfinished, and changes nothing
>
> — `spec.md §5, AC-08, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add the placement latency run: 20 warm-up, 200 measured, report p95 — `…Orders.IntegrationTests/`
- [ ] Add the read latency run with the same shape
- [ ] Add the throughput smoke test: 10 s warm-up, 30 s measured at a fixed concurrency
- [ ] Publish all three figures from the automated build in a form a person can read
- [ ] Make a miss **report**, not fail — and make that explicit in the test, so nobody later "fixes" it into a gate
- [ ] Keep the module's whole suite under three minutes, or gate the throughput run behind a category

## Edge cases

| Case | Behaviour |
|---|---|
| The build's hardware is slow that day | The figure is published and the build stays green. That is the designed behaviour, not a loophole |
| A placement regresses from 50 ms to 190 ms | Still inside the budget, still green. The published figure is what a person reviews |
| Every placement uses one caller reference | Measures the retry path, not placement. Mint a fresh reference per request |
| The suite creeps past three minutes | Gate the throughput run, do not drop the measurement |

## Definition of Done

- [ ] Three figures are produced and published by the automated build: placement p95, read p95, placement throughput
- [ ] Each test states its warm-up and measured counts, matching spec §6 exactly
- [ ] A miss reports and does not fail the build; a comment in each test says why
- [ ] The module's whole suite stays under three minutes
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
