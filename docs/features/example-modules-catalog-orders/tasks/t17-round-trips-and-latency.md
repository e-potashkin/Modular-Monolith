---
id: T17
title: "Count database round trips for every command and publish the latency figures"
layer: "tests"
deps: ["T7", "T9", "T12"]
blocks: []
acs: ["AC-06", "AC-08"]
files_hint: ["src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/Performance", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/OrdersPerformanceTests.cs", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/PlaceOrderRoundTripTests.cs", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/RoundTripCounter.cs", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/PerformanceReport.cs", "src/SharedKernel/ModularMonolith.SharedKernel.TestUtilities"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T17 — Count database round trips for every command and publish the latency figures

## Place in the sequence

- **Blocked by:** T7 — Read one product and list products by page number with a total · T9 — Discontinue a product and publish the module event from a domain-event handler · T12 — Place an order through the Catalog's service contract with a price snapshot on each line · **Blocks:** nothing · **Wave:** 6 — after every command of both modules exists (T7, T9, T12).
- **Lane:** shares the Orders integration test project with T13 by file, not by directory: it names its own four files. It runs beside T13.

## Why (user story)

> **As a** module author
> **I want** the example modules to show a readable domain model, a flat handler and both ways one
> module reaches another
> **So that** I can copy them into my own module without copying machinery I do not need
>
> — `spec.md §4, US-08, verbatim` · full text: [spec.md](../spec.md)

This task measures what the example claims: a module author can copy the handlers and stay inside the cost budget.

## Inlined context

> **Hard rule:** Database round trips per command: ≤ 2 for every command of either module, counted
> before its commit — one per database command, however many statements it carries. For placement: one
> read through the Catalog's service contract and one write. Work after the commit — a domain-event
> handler, and the Orders module's reaction to a module event — falls outside the budget. It fails on
> a third round trip.
>
> — `spec.md §6, row «Database round trips per command», abridged` · full text: [spec.md](../spec.md)

> Latency p95: placing an order ≤ 200 ms; reading one order or one product ≤ 100 ms; listing one page
> of 50 products from 10,000 ≤ 150 ms. Each suite runs against a container-backed database, 20 warm-up
> requests, then 200 measured. Published; a miss does not fail the build.
>
> — `spec.md §6, latency rows, abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes. The Catalog latency test seeds 10,000 products with `ProductFixtures.Many(10000)`.

## API contract

- Measures `POST /api/v1/orders`, `GET /api/v1/orders/{id}`, `GET /api/v1/products/{id}` and `GET /api/v1/products?page=&pageSize=50`.

— `contracts/openapi.yaml, paths, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-06 — happy path, placing an order

> **Given** active products in the catalog
> **When** the calling service places an order naming those products with a quantity for each
> **Then** the system stores a placed order whose every line carries the product's price at that
> moment, answers with the new order's identifier, and records that an order was placed
>
> — `spec.md §5, AC-06, verbatim` · full text: [spec.md](../spec.md)

### AC-08 — cross-context, the catalog decides what can be ordered

> **Given** an order naming one or more products the Catalog does not hold, or products the Catalog
> has discontinued
> **When** the calling service places the order
> **Then** the system stores nothing and tells the calling service every product that cannot be
> ordered, each with its own reason — the Catalog does not hold it, or the Catalog has discontinued
> it; the two reasons are distinct. Orders learned this by asking the Catalog once, about all the
> order's products together, through its service contract and in no other way
>
> — `spec.md §5, AC-08, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Move `RoundTripCounter` and `PerformanceReport` to the shared fixtures project so both modules use one copy — `src/SharedKernel/ModularMonolith.SharedKernel.TestUtilities/`
- [x] Add a round-trip test for each Catalog command (add, discontinue): at most 2 before the commit; fail on a third — `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/Performance/`
- [x] Rewrite the Orders round-trip tests for place, confirm and cancel. For placement the Catalog read through `IProductCatalog` counts as one of the two — `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/PlaceOrderRoundTripTests.cs`
- [x] Publish p95 for placing an order and reading one order — `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/OrdersPerformanceTests.cs`
- [x] Publish p95 for reading one product, and for listing one page of 50 from 10,000 — `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/Performance/`
- [x] Use 20 warm-up requests and then 200 measured. A latency miss is published and does not fail the test

## Edge cases

| Case | Behaviour |
|---|---|
| A third round trip before the commit | The test fails |
| An order and its lines stored together | One round trip: the counter counts database commands, not statements |
| Work after the commit — a domain-event handler, the reaction | Outside the budget; not counted |
| p95 above its target | Published; the build stays green |
| The Orders placement test has no Catalog schema | It runs through the host or registers the Catalog module in its fixture, so the read through the service contract is a real database command |

## Definition of Done

- [x] five round-trip tests exist (add, discontinue, place, confirm, cancel) and each fails on a third round trip
- [x] the placement test counts exactly one read through `IProductCatalog` and one write
- [x] the four p95 figures appear in the test output with their targets
- [x] a latency miss does not fail the build
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
