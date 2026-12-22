---
id: T27
title: "Pin the price snapshot across the modules and the Catalog's published contract"
layer: "tests"
deps: ["T24"]
blocks: ["T29"]
acs: ["AC-01", "AC-05", "AC-06"]
files_hint: ["tests/ModularMonolith.Host.Tests/ExampleModulesTests.cs", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.UnitTests/ContractFidelityTests.cs", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/ReadProductsTests.cs"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T27 — Pin the price snapshot across the modules and the Catalog's published contract

Follow-up to the review of 2026-12-22: [review-2026-12-22.md](../_review/review-2026-12-22.md).

## Findings to resolve

### F7 — [stage-1] No test reads the Catalog's real price on a stored order

- **Where:** `tests/ModularMonolith.Host.Tests/ExampleModulesTests.cs:33-138`
- **Touches:** AC-06; `test-plan.md:69-70`
- **Severity:** should-fix. Confirmed.
- **Problem:** The host tests read only the order's status. Every Orders suite uses a fake catalog with one fixed price.
- **Fix:** Add one host test with two prices. Assert each line's price, change one product's row with SQL, and assert again.
- **Verdict:** Fix now.

### F8 — [stage-1] The Catalog's HTTP contract has no contract test

- **Where:** `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests/ContractFidelityTests.cs:22`, `:40`
- **Touches:** AC-01, AC-05; `test-plan.md:54`, `:64`
- **Severity:** should-fix. Confirmed.
- **Problem:** The Catalog tests read the same records that the service writes, so a renamed response field breaks no test.
- **Fix:** Assert the exact JSON field names. Check the `Catalog.` codes and the products paths against `openapi.yaml`.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

### AC-01 (US-01) — happy path, adding a product

> **Given** a calling service holding a product name and a price
> **When** it adds the product
> **Then** the system stores an active product, answers with the new product's identifier, and
> records that a product was added. A name another product already carries is accepted
>
> — `spec.md §5, AC-01, verbatim`

### AC-05 (US-03) — happy path, reading and listing products

> **Given** a catalog holding more products than one page, some active and some discontinued
> **When** the calling service reads one product, or lists products naming a page number and a page
> size
> **Then** the system shows that product with its product status, or shows that page together with
> the total number of products. The list holds active and discontinued products alike, each with
> its product status, ordered by name and then by product identifier, so two products that share a
> name keep their places. A calling service that names no page size gets 20 products, and a page
> number past the last page shows no products and the same total
>
> — `spec.md §5, AC-05, verbatim`

### AC-06 (US-04) — happy path, placing an order

> **Given** active products in the catalog
> **When** the calling service places an order naming those products with a quantity for each
> **Then** the system stores a placed order whose every line carries the product's price at that
> moment, answers with the new order's identifier, and records that an order was placed
>
> — `spec.md §5, AC-06, verbatim`

## Definition of Done

- [x] A host test reads each line's real Catalog price and reads it again after the product row changes; Catalog tests pin the JSON field names and compare the published strings with openapi.yaml.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
