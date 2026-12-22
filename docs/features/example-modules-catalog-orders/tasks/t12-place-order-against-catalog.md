---
id: T12
title: "Place an order through the Catalog's service contract with a price snapshot on each line"
layer: "app"
deps: ["T8", "T11"]
blocks: ["T13", "T17"]
acs: ["AC-06", "AC-07", "AC-08", "AC-12", "AC-12b"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Domain", "src/Modules/Orders/ModularMonolith.Modules.Orders.Application", "src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence", "src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1", "shared/ModularMonolith.Contracts/Orders", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.ApiTests", "docs/features/example-modules-catalog-orders/migrations/02_create_orders.up.sql", "docs/features/example-modules-catalog-orders/migrations/02_create_orders.down.sql"]
owner: "Eugene Potashkin"
estimate: "L"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T12 — Place an order through the Catalog's service contract with a price snapshot on each line

## Place in the sequence

- **Blocked by:** T8 — Publish the Catalog contracts and answer one verdict per product · T11 — Return the refusal reason from Order.Confirm and Order.Cancel · **Blocks:** T13 — Cancel the open orders for a discontinued product in one save · T17 — Count database round trips for every command and publish the latency figures · **Wave:** 5 — it needs `IProductCatalog` (T8) and the reworked aggregate (T11).
- **Lane:** Orders lane, serialized between T11 and T13. It regenerates the Orders initial migration, so it also sits in the migration order after T5.

## Why (user story)

> **As a** calling service
> **I want** to place an order for products the catalog holds
> **So that** the order records what was bought and at what price
>
> — `spec.md §4, US-04, verbatim` · full text: [spec.md](../spec.md)

This task is the synchronous crossing: Orders asks the Catalog once, stores the order with the prices, and shows them when the order is read.

## Inlined context

> Shape invalid → refusal, nothing stored, the Catalog is not asked. Shape valid → Orders asks the
> Catalog for a verdict for all the products in one call; the Catalog reads the products in schema
> `catalog` and returns one verdict per product. A product not held or discontinued → every refused
> product with its own reason, nothing stored. Every product can be ordered → build the order with a
> price snapshot on each line, store the order and its lines in schema `orders`, answer with the new
> order identifier.
>
> — `sad.md §6, «Critical flow 1: placing an order», abridged` · full text: [sad.md](../sad.md)

> Chosen: Verdict per product. The Catalog publishes the interface and the verdict type in
> `ModularMonolith.Modules.Catalog.Contracts`, implements it in its `Application` project as one
> untracked query over the requested identifiers, and registers it. Orders' `Application` project
> references the Catalog's `Contracts` project and takes the interface by constructor injection. For
> each product the answer is one of three: can be ordered with its price, not held, or discontinued.
>
> — `adr/0001-return-a-verdict-per-product-from-one-batch-service-contract-call.md, Decision outcome, abridged` · full text: [adr/0001-return-a-verdict-per-product-from-one-batch-service-contract-call.md](../adr/0001-return-a-verdict-per-product-from-one-batch-service-contract-call.md)

> Chosen: Snapshot on the line — the order line stores the price returned by the service contract at
> placement. Reading an order stays inside Orders and makes no call to the Catalog.
>
> — `adr/0011-copy-the-price-onto-the-order-line-at-placement.md, Decision outcome, abridged` · full text: [adr/0011-copy-the-price-onto-the-order-line-at-placement.md](../adr/0011-copy-the-price-onto-the-order-line-at-placement.md)

> **Hard rule:** Database round trips per command: ≤ 2 for every command of either module, counted
> before its commit — one per database command, however many statements it carries. For placement: one
> read through the Catalog's service contract and one write. Work after the commit — a domain-event
> handler, and the Orders module's reaction to a module event — falls outside the budget. It fails on
> a third round trip.
>
> — `spec.md §6, row «Database round trips per command», abridged` · full text: [spec.md](../spec.md)

> **Hard rule:** Length of the placement handler — baseline: 197 lines. Target: ≤ 60 lines when this
> feature merges.
>
> — `spec.md §7, first measure, verbatim` · full text: [spec.md](../spec.md)

> **Hard rule:** The staged `.up.sql` and `.down.sql` files under `./migrations/` are a design
> artifact. They state the DDL that each generated migration must produce. `implement` does not copy
> them into a migrations folder. It writes the entity configurations, runs `dotnet ef migrations add`,
> and compares the generated migration with these files.
>
> — `data-model.md, header note, abridged` · full text: [data-model.md](../data-model.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Table | Column | Type | Constraints | Change |
|---|---|---|---|---|
| `orders.order_lines` | `Price` | `numeric` | NOT NULL, no precision | added — the price snapshot (ADR-0011) |
| `orders.order_lines` | `ProductId` | `uuid` | PK (second), **no foreign key** | new index `IX_order_lines_ProductId`, not unique |
| `orders.order_lines` | `OrderId`, `Quantity` | `uuid`, `integer` | PK (first) with FK to `orders.orders(Id)` ON DELETE CASCADE; NOT NULL | kept |

— `data-model.md §Entities, table orders.order_lines, abridged` · full text: [data-model.md](../data-model.md)

Regenerate the one `InitialCreate` migration and compare it with the staged pair `docs/features/example-modules-catalog-orders/migrations/02_create_orders.up.sql` / `02_create_orders.down.sql` (design artifact, compare only).

## API contract

- `POST /api/v1/orders` → `201` `PlaceOrderResponse` {`id`} with `Location` · errors: `400` `ValidationProblemDetails`, `409 Orders.ProductsCannotBeOrdered` with `products`: [{`productId`, `reason`: `notHeld` or `discontinued`}] listing every refused product.
- Request: `lines` (1 to 100 items), each {`productId` uuid, `quantity` 1 to 10000}. The caller sends no price.
- `GET /api/v1/orders/{id}` → `200` `OrderResponse` {`id`, `status`, `placedOn`, `lines`: [{`productId`, `quantity`, `price`}]} · errors: `404 Orders.OrderNotFound`.

— `contracts/openapi.yaml, operationId placeOrder and getOrder, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-06 — happy path, placing an order

> **Given** active products in the catalog
> **When** the calling service places an order naming those products with a quantity for each
> **Then** the system stores a placed order whose every line carries the product's price at that
> moment, answers with the new order's identifier, and records that an order was placed
>
> — `spec.md §5, AC-06, verbatim` · full text: [spec.md](../spec.md)

### AC-07 — error, an invalid order

> **Given** a calling service submitting an order with no lines, more than 100 lines, a quantity
> below one or above 10,000, or one product named on two lines
> **When** it places the order
> **Then** the system stores nothing and tells the calling service which part is wrong and what it
> must be
>
> — `spec.md §5, AC-07, verbatim` · full text: [spec.md](../spec.md)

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

### AC-12 — happy path, reading an order back

> **Given** a stored order
> **When** the calling service reads it
> **Then** the system shows its state, when it was placed, and each line with its product, its
> quantity and its price snapshot
>
> — `spec.md §5, AC-12, verbatim` · full text: [spec.md](../spec.md)

### AC-12b — error, reading an order that does not exist

> **Given** a calling service naming an order the module does not hold
> **When** it reads that order
> **Then** the system tells the calling service that the order was not found
>
> — `spec.md §5, AC-12b, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Reference `Catalog.Contracts` from `Orders.Application`, and nothing else of the Catalog — `src/Modules/Orders/ModularMonolith.Modules.Orders.Application/ModularMonolith.Modules.Orders.Application.csproj`
- [x] Give `OrderLine` a `Price`; make the factory `Order.Place(lines, placedOn)` return the `Order` directly and check nothing — `src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/`
- [x] Move every shape rule to `PlaceOrderCommandValidator`: at least one line, at most 100, quantity 1 to 10,000, no product on two lines — `src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/`
- [x] Rewrite `PlaceOrderCommandHandler` flat, at most 60 lines: one `GetVerdictsAsync` call for all the products; when any verdict refuses, return `OrderErrors.ProductsCannotBeOrdered` with every refused product and its reason in the error metadata; otherwise build the lines with the verdict prices, add, one `SaveChangesAsync`
- [x] Add `ProductsCannotBeOrdered` (Conflict, code `Orders.ProductsCannotBeOrdered`, metadata key `products`) — `src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Errors/OrderErrors.cs`. `ApiController` already copies error metadata into the `ProblemDetails` extensions; map no status code in the module
- [x] Map `Price` and the index on `ProductId`; delete and regenerate `InitialCreate`; compare with the staged pair — `src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/`
- [x] Add `price` to the read model and to `OrderLineResponse` — `src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Queries/GetOrder/`, `shared/ModularMonolith.Contracts/Orders/`
- [x] Rewrite the tests with a fake `IProductCatalog`; add `OrderFixtures.Placed`, `Confirmed`, `Cancelled` with priced lines — `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.*`

## Edge cases

| Case | Behaviour |
|---|---|
| No lines, 101 lines, quantity 0 or 10,001, one product on two lines | 400 naming the wrong part; nothing stored; the Catalog is not asked |
| One product not held and one discontinued | 409 listing both, each with its own reason; a product that can be ordered is not listed; nothing stored |
| Every product can be ordered | 201; each line stores the verdict's price |
| The caller sends a price field | The price is never taken from the caller |
| Reading an order | No call to the Catalog; the stored snapshot is shown |
| Reading an order the module does not hold | 404 `Orders.OrderNotFound` |
| A third database round trip in placement | The round-trip test fails |

## Definition of Done

- [x] `PlaceOrderCommandHandler.cs` is at most 60 lines, with no base class and no catch
- [x] a test with a fake `IProductCatalog` asserts one call for all the products
- [x] validator tests cover each AC-07 rule and its boundary values
- [x] a test over a mixed order asserts the 409 body lists every refused product with `notHeld` or `discontinued`
- [x] the round-trip test fails on a third round trip; the migration matches the staged pair; the migration test applies and reverts with 0 failures
- [x] `Orders.Application` references `Catalog.Contracts` and no other Catalog project; the boundary suite passes
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
