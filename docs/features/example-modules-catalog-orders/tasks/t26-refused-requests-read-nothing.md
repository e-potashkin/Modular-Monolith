---
id: T26
title: "Prove that a refused request makes no database round trip"
layer: "tests"
deps: []
blocks: ["T29"]
acs: ["AC-05b", "AC-07"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.TestUtilities/RoundTripCounter.cs", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/ReadProductsTests.cs", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/PlaceOrderRoundTripTests.cs"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T26 — Prove that a refused request makes no database round trip

Follow-up to the review of 2026-12-22: [review-2026-12-22.md](../_review/review-2026-12-22.md).

## Findings to resolve

### F6 — [stage-1] No test shows that a refused request reads nothing

- **Where:** `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/ReadProductsTests.cs:119-138`
- **Touches:** AC-05b, AC-07; `test-plan.md:67`, `:73`
- **Severity:** should-fix. Confirmed.
- **Problem:** Both planned integration tests with zero round trips are missing. The behaviour looks correct.
- **Fix:** Attach `RoundTripCounter` in both suites and assert zero.
- **Verdict:** Fix now.

### F17 — [stage-2] `RoundTripCounter` does not count synchronous commands

- **Where:** `src/SharedKernel/ModularMonolith.SharedKernel.TestUtilities/RoundTripCounter.cs:25-47`
- **Touches:** spec §6
- **Severity:** minor. Confirmed.
- **Problem:** A synchronous query would pass the round-trip budget unseen.
- **Fix:** Override the three synchronous methods too.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

### AC-05b (US-03) — error, a product that does not exist or a page out of bounds

> **Given** a calling service naming a product the catalog does not hold, or asking for a page
> number below one, or for a page size below one or above 100
> **When** it reads or lists
> **Then** the system tells the calling service that the product was not found, or what a page
> number or a page size must be, and reads nothing else
>
> — `spec.md §5, AC-05b, verbatim`

### AC-07 (US-04) — error, an invalid order

> **Given** a calling service submitting an order with no lines, more than 100 lines, a quantity
> below one or above 10,000, or one product named on two lines
> **When** it places the order
> **Then** the system stores nothing and tells the calling service which part is wrong and what it
> must be
>
> — `spec.md §5, AC-07, verbatim`

## Definition of Done

- [x] A page out of bounds and an order with no lines each count zero round trips; RoundTripCounter also counts synchronous commands.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
