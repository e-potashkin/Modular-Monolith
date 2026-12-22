---
id: T24
title: "Answer 400 to a missing price, a missing product, a null line and a NUL character"
layer: "app"
deps: []
blocks: ["T27", "T29"]
acs: ["AC-02", "AC-07"]
files_hint: ["shared/ModularMonolith.Contracts/Catalog/Requests/AddProductRequest.cs", "shared/ModularMonolith.Contracts/Orders/Requests/OrderLineRequest.cs", "src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T24 — Answer 400 to a missing price, a missing product, a null line and a NUL character

Follow-up to the review of 2026-12-22: [review-2026-12-22.md](../_review/review-2026-12-22.md).

## Findings to resolve

### F2 — [stage-1] A product sent without a price is stored at price 0

- **Where:** `shared/ModularMonolith.Contracts/Catalog/Requests/AddProductRequest.cs:6`
- **Touches:** AC-02; `contracts/openapi.yaml:509`, `:596`
- **Severity:** should-fix. Confirmed at runtime.
- **Problem:** The contract requires `price`. A missing `price` becomes 0, passes the validator and answers 201. No endpoint can change it. In Orders, a missing `productId` becomes the empty GUID and answers 409, not 400.
- **Fix:** Refuse a missing required field with 400, in both modules. An explicit price of 0 stays valid. Test each case.
- **Verdict:** Fix now.

### F3 — [stage-2] A null order line answers 500

- **Where:** `src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs:33`
- **Touches:** AC-07 by intent
- **Severity:** should-fix. Confirmed at runtime.
- **Problem:** `{"lines":[null]}` causes a `NullReferenceException` before the validator runs.
- **Fix:** Answer 400 and name the line. Keep the duplicate check in `PlaceOrderCommandValidator` safe for null.
- **Verdict:** Fix now.

### F12 — [stage-2] A product name with U+0000 answers 500

- **Where:** `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/AddProduct/AddProductCommandValidator.cs:12-14`
- **Touches:** AC-02 by intent
- **Severity:** minor. Confirmed at runtime.
- **Problem:** The validator accepts the character and PostgreSQL refuses it.
- **Fix:** Refuse the character in the name rule.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

### AC-02 (US-01) — error, an invalid product

> **Given** a calling service submitting a product with a blank name, a name longer than 200
> characters, or a negative price
> **When** it adds the product
> **Then** the system stores nothing and tells the calling service which field is wrong and what it
> must be
>
> — `spec.md §5, AC-02, verbatim`

### AC-07 (US-04) — error, an invalid order

> **Given** a calling service submitting an order with no lines, more than 100 lines, a quantity
> below one or above 10,000, or one product named on two lines
> **When** it places the order
> **Then** the system stores nothing and tells the calling service which part is wrong and what it
> must be
>
> — `spec.md §5, AC-07, verbatim`

## Definition of Done

- [x] Each of the four inputs answers 400 and stores nothing; an explicit price of 0 is still accepted.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
