---
id: T7
title: "Read one product and list products by page number with a total"
layer: "app"
deps: ["T5"]
blocks: ["T17"]
acs: ["AC-05", "AC-05b"]
files_hint: ["src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries", "src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1", "shared/ModularMonolith.Contracts/Catalog", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.UnitTests", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.ApiTests"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T7 — Read one product and list products by page number with a total

## Place in the sequence

- **Blocked by:** T5 — Create the Catalog module's initial migration · **Blocks:** T17 — Count database round trips for every command and publish the latency figures · **Wave:** 4 — after T5.
- **Lane:** shares the controller, the wire-contract folder and the Catalog test projects with T6 and T9 — serialized after T6, which creates `ProductsController`.

## Why (user story)

> **As a** calling service
> **I want** to read one product and list products a page at a time
> **So that** I can see what the catalog holds without loading all of it
>
> — `spec.md §4, US-03, verbatim` · full text: [spec.md](../spec.md)

This task delivers the whole story: one product by identifier, and one bounded page with the total.

## Inlined context

> Read one: read the product by identifier → product not found, or the product with its name, price
> and product status. List: page number below one, or page size below one or above 100 → refusal,
> nothing is read. Shape valid, with a page size of 20 when the client names none → count all the
> products, then read one page ordered by name and then by product identifier; a page past the last
> one returns none and the same total.
>
> — `sad.md §6, «Browse the catalog», abridged` · full text: [sad.md](../sad.md)

> Chosen: Page number with a total — skip and take by page number, plus a count of all products.
>
> — `adr/0015-page-the-product-list-by-page-number-with-a-total.md, Decision outcome, abridged` · full text: [adr/0015-page-the-product-list-by-page-number-with-a-total.md](../adr/0015-page-the-product-list-by-page-number-with-a-total.md)

> Validation: shape and range in a FluentValidation validator; business rules in a transition method;
> the factory checks nothing. The list query takes a validator for its page number and page size. The
> rule becomes «a query takes a validator only for the shape of its input, never for a business rule».
>
> — `sad.md §8, row «Validation», abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** Largest page a caller may ask for: 100 products — a test asking for 101 and asserting
> the refusal.
>
> — `spec.md §6, row «Largest page a caller may ask for», abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

Read-only.

| Access pattern | Index |
|---|---|
| read one product by `Id`, untracked | `PK_products` |
| read one page ordered by `Name`, then `Id` | `IX_products_Name_Id` |
| count all products | none |

— `data-model.md §Entities, catalog.products access patterns, abridged` · full text: [data-model.md](../data-model.md)

## API contract

- `GET /api/v1/products/{id}` → `200` `ProductResponse` {`id`, `name`, `price`, `status`} · errors: `404 Catalog.ProductNotFound`.
- `GET /api/v1/products?page=&pageSize=` → `200` `ProductPageResponse` {`items`, `total`} · errors: `400` `ValidationProblemDetails` (`Page`, `PageSize`).
- `page`: integer, minimum 1, default 1. `pageSize`: integer, 1 to 100, default 20. `status`: `active` or `discontinued`.

— `contracts/openapi.yaml, operationId getProduct and listProducts, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-05 — happy path, reading and listing products

> **Given** a catalog holding more products than one page, some active and some discontinued
> **When** the calling service reads one product, or lists products naming a page number and a page
> size
> **Then** the system shows that product with its product status, or shows that page together with
> the total number of products. The list holds active and discontinued products alike, each with
> its product status, ordered by name and then by product identifier, so two products that share a
> name keep their places. A calling service that names no page size gets 20 products, and a page
> number past the last page shows no products and the same total
>
> — `spec.md §5, AC-05, verbatim` · full text: [spec.md](../spec.md)

### AC-05b — error, a product that does not exist or a page out of bounds

> **Given** a calling service naming a product the catalog does not hold, or asking for a page
> number below one, or for a page size below one or above 100
> **When** it reads or lists
> **Then** the system tells the calling service that the product was not found, or what a page
> number or a page size must be, and reads nothing else
>
> — `spec.md §5, AC-05b, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Add `GetProductQuery` and its handler: one untracked read by identifier, or `ProductErrors.ProductNotFound` — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/GetProduct/`
- [x] Add `ListProductsQuery`, its validator (page ≥ 1, page size 1 to 100) and its handler: one count, then one page ordered by name and then identifier, untracked — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/ListProducts/`
- [x] Add `ProductResponse` and `ProductPageResponse`; render the status as `active` or `discontinued` — `shared/ModularMonolith.Contracts/Catalog/`
- [x] Add the two `GET` actions; default `page` to 1 and `pageSize` to 20 — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs`
- [x] Write the tests, with `ProductFixtures.Active`, `Discontinued` and `Many(count)` — `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.UnitTests/`, `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/`, `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.ApiTests/`

## Edge cases

| Case | Behaviour |
|---|---|
| No page size named | 20 products |
| Page size 101 | 400 on `PageSize`; nothing is read. Page size 100 is accepted |
| Page 0, or page size 0 | 400 saying what the value must be; nothing is read |
| A page number past the last page | 200 with no items and the same total |
| Two products share a name | They keep their places on every call: the identifier breaks the tie |
| A product the Catalog does not hold | 404 `Catalog.ProductNotFound` |
| Discontinued products | Listed with `status` = `discontinued`; the total counts them |

## Definition of Done

- [x] a list test over more products than one page asserts order, page content and total
- [x] a test asks for page size 101 and asserts the refusal (spec §6, largest page)
- [x] a test proves a query changes nothing however often it runs
- [x] tests cover the 404, the default page size and the page past the end
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
