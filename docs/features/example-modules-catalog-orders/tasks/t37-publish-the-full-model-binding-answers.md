---
id: T37
title: "Publish the full model-binding answers in the contract"
layer: "docs"
deps: []
blocks: []
acs: ["AC-02", "AC-07"]
files_hint: ["docs/features/example-modules-catalog-orders/contracts/openapi.yaml"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T37 — Publish the full model-binding answers in the contract

Follow-up to the third review of 2026-12-22: [review-2026-12-22-3.md](../_review/review-2026-12-22-3.md).

## Findings to resolve

### F34 — [stage-1] The contract's model-binding answers are incomplete

- **Where:** `docs/features/example-modules-catalog-orders/contracts/openapi.yaml:89-91`, `:321-324`, `:364`
- **Touches:** AC-02, AC-07
- **Severity:** minor. Confirmed at runtime by the reviewer. The status and the body structure are correct.
- **Problem:** The `productId` example stops after `System.Guid.`; the service adds `Path: $.lines[0].productId | LineNumber: 0 | BytePositionInLine: 27.` A missing `name` answers `The Name field is required.` and a missing `lines` answers `The Lines field is required.` The contract shows neither.
- **Fix:** Put the full message in the example. Add one sentence about a missing `name` or `lines` to the two 400 descriptions.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

### AC-02 (US-01) — error, an invalid product

> **Given** a calling service submitting a product with a blank name, a name longer than 200
> characters, a name that carries a NUL character, no price, or a negative price
> **When** it adds the product
> **Then** the system stores nothing and tells the calling service which field is wrong and what it
> must be
>
> — `spec.md §5, AC-02, verbatim`

### AC-07 (US-04) — error, an invalid order

> **Given** a calling service submitting an order with no lines, more than 100 lines, a null line, a
> line that names no product, a quantity below one or above 10,000, or one product named on two lines
> **When** it places the order
> **Then** the system stores nothing and tells the calling service which part is wrong and what it
> must be
>
> — `spec.md §5, AC-07, verbatim`

## Definition of Done

- [x] The productId example and the messages for a missing name and a missing lines match what the service answers.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
