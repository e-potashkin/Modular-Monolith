---
id: T8
title: "Publish the Catalog contracts and answer one verdict per product"
layer: "app"
deps: ["T5"]
blocks: ["T9", "T12"]
acs: ["AC-08"]
files_hint: ["src/Modules/Catalog/ModularMonolith.Modules.Catalog.Contracts", "src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/ProductCatalog", "src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/DependencyInjection.cs", "src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/ModularMonolith.Modules.Catalog.Application.csproj", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/ProductCatalogTests.cs", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.UnitTests/ProductVerdictTests.cs"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T8 — Publish the Catalog contracts and answer one verdict per product

## Place in the sequence

- **Blocked by:** T5 — Create the Catalog module's initial migration · **Blocks:** T9 — Discontinue a product and publish the module event from a domain-event handler · T12 — Place an order through the Catalog's service contract with a price snapshot on each line · **Wave:** 4 — after T5; it runs beside the T6 and T7 lane because it names its own files.
- **Lane:** own lane inside the Catalog. T9, T12 and T13 consume the contracts project it fills.

## Why (user story)

> **As a** calling service
> **I want** to place an order for products the catalog holds
> **So that** the order records what was bought and at what price
>
> — `spec.md §4, US-04, verbatim` · full text: [spec.md](../spec.md)

This task is the Catalog's half of placement: the one synchronous call Orders makes to learn what can be ordered and at what price.

## Inlined context

> Chosen: Verdict per product. The Catalog publishes the interface and the verdict type in
> `ModularMonolith.Modules.Catalog.Contracts`, implements it in its `Application` project as one
> untracked query over the requested identifiers, and registers it. Orders' `Application` project
> references the Catalog's `Contracts` project and takes the interface by constructor injection. For
> each product the answer is one of three: can be ordered with its price, not held, or discontinued.
>
> — `adr/0001-return-a-verdict-per-product-from-one-batch-service-contract-call.md, Decision outcome, abridged` · full text: [adr/0001-return-a-verdict-per-product-from-one-batch-service-contract-call.md](../adr/0001-return-a-verdict-per-product-from-one-batch-service-contract-call.md)

> The service contract's implementation lives in the Catalog's `Application` project and reads through
> the shared repository's untracked query. It needs no new abstraction.
>
> — `sad.md §5, tactical decisions, verbatim` · full text: [sad.md](../sad.md)

> Type names fixed by this breakdown, as `sad.md` §11 risk row 10 asked: the domain event is
> `ProductDiscontinued` in `ModularMonolith.Modules.Catalog.Domain.Events`; the module event is
> `ProductDiscontinuedModuleEvent(Guid ProductId)` in `ModularMonolith.Modules.Catalog.Contracts`; the
> service contract is `IProductCatalog` with one method `GetVerdictsAsync(IReadOnlyCollection<Guid>
> productIds, CancellationToken)`; the verdict type is `ProductVerdict`.
>
> — `tasks/_epic.md §Decisions this breakdown made, type names, abridged` · full text: [_epic.md](./_epic.md)

> Event: product discontinued. A plain C# record in `ModularMonolith.Modules.Catalog.Contracts`, one
> field `ProductId` (`Guid`). No marker interface, no identifier, no timestamp, no version suffix.
> Published when `POST /api/v1/products/{id}/discontinue` answers `204`; not published on `404`, `409`
> or `500`. Delivery: at most once.
>
> — `contracts/events.md §Event: product discontinued, abridged` · full text: [events.md](../contracts/events.md)

> **Hard rule:** Database round trips per command: ≤ 2 for every command of either module, counted
> before its commit — one per database command, however many statements it carries. For placement: one
> read through the Catalog's service contract and one write. Work after the commit — a domain-event
> handler, and the Orders module's reaction to a module event — falls outside the budget. It fails on
> a third round trip.
>
> — `spec.md §6, row «Database round trips per command», abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

Read-only.

| Access pattern | Index |
|---|---|
| read several products by a set of `Id` values, untracked | `PK_products` |

— `data-model.md §Entities, catalog.products access patterns, abridged` · full text: [data-model.md](../data-model.md)

## API contract

Internal — no API surface. The surface is the module-to-module contract in `ModularMonolith.Modules.Catalog.Contracts`: `IProductCatalog`, `ProductVerdict` and the record `ProductDiscontinuedModuleEvent`.

## Acceptance criteria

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

- [x] Add `IProductCatalog` with `Task<IReadOnlyList<ProductVerdict>> GetVerdictsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken)` — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Contracts/`
- [x] Add `ProductVerdict` so that a caller cannot read a price from a refused product: three cases — can be ordered with its price, not held, discontinued — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Contracts/`
- [x] Add the record `ProductDiscontinuedModuleEvent(Guid ProductId)` — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Contracts/`. T9 publishes it and T13 handles it
- [x] Implement `IProductCatalog` as one untracked query over the requested identifiers; return one verdict for each requested identifier, in request order — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/ProductCatalog/`
- [x] Reference `Catalog.Contracts` from `Catalog.Application` and register the implementation as scoped — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/`
- [x] Write the tests — `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/ProductCatalogTests.cs`, `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.UnitTests/ProductVerdictTests.cs`

## Edge cases

| Case | Behaviour |
|---|---|
| An identifier the Catalog does not hold | Verdict «not held» for that identifier; the other verdicts are unaffected |
| A discontinued product | Verdict «discontinued», distinct from «not held», with no price |
| An active product | Verdict «can be ordered» with the product's price |
| 100 identifiers | Still one database round trip |
| An empty set | An empty answer; no database round trip is required |
| `Catalog.Contracts` gains a project reference | Wrong: it keeps zero project references (ADR-0003) |

## Definition of Done

- [x] an integration test over active, discontinued and unknown identifiers asserts the three distinct verdicts
- [x] a round-trip test asserts one database command for the whole set
- [x] `Catalog.Contracts` has zero project references and no reference to MediatR or EF Core
- [x] the boundary suite passes
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
