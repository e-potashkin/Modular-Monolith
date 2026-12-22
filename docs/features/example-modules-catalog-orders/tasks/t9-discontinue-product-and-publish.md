---
id: T9
title: "Discontinue a product and publish the module event from a domain-event handler"
layer: "app"
deps: ["T1", "T2", "T6", "T8"]
blocks: ["T16", "T17", "T18", "T19"]
acs: ["AC-04", "AC-04b", "AC-04c", "AC-16"]
files_hint: ["src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct", "src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.UnitTests", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.ApiTests"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T9 — Discontinue a product and publish the module event from a domain-event handler

## Place in the sequence

- **Blocked by:** T1 — Deliver module events through an in-memory event bus with a hosted reader · T2 — Answer every unhandled exception with one fixed 500 body · T6 — Add a product through a flat handler and an open endpoint · T8 — Publish the Catalog contracts and answer one verdict per product · **Blocks:** T16 — Prove both crossings and the migration pass end to end through the host · T17 — Count database round trips for every command and publish the latency figures · T18 — Rewrite AGENTS.md and the rule files to describe the two modules · T19 — Write the Catalog and Orders READMEs and mark the old spec superseded · **Wave:** 5 — it needs the event bus (T1), the fixed 500 answer (T2), the controller (T6) and the module event record (T8).
- **Lane:** shares the controller and the Catalog test projects with T6 and T7 — serialized after them.

## Why (user story)

> **As a** calling service
> **I want** to discontinue a product
> **So that** the catalog reflects what can be sold
>
> — `spec.md §4, US-02, verbatim` · full text: [spec.md](../spec.md)

This task delivers the story and the one worked instance of a domain event reaching a handler.

## Inlined context

> Load the product. Not held or already discontinued → refusal, nothing changed. Active → store the
> product as discontinued; the save dispatches the domain event after the commit; the kernel runs the
> handler that publishes the module event. The handler fails → dispatch exception, the change stays
> stored, the caller gets «request failed, no business reason». The handler succeeds → publish product
> discontinued on the event bus and answer «product discontinued»; the hosted reader works outside the
> request.
>
> — `sad.md §6, «Critical flow 2», abridged` · full text: [sad.md](../sad.md)

> Chosen: Domain-event handler publishes — the command handler saves; the interceptor dispatches the
> domain event after the commit; a Catalog handler for it hands the module event to `IEventBus`. The
> command handler stays a load, a transition and a save.
>
> — `adr/0009-publish-the-module-event-from-a-catalog-domain-event-handler.md, Decision outcome, abridged` · full text: [adr/0009-publish-the-module-event-from-a-catalog-domain-event-handler.md](../adr/0009-publish-the-module-event-from-a-catalog-domain-event-handler.md)

> Chosen: Transition method returns the reason — `Discontinue`, `Confirm` and `Cancel` return
> `ErrorOr<Success>`; the factory returns the aggregate directly. The handler cannot call the move
> without the check. Shape and range stay in the FluentValidation validator, which runs before the
> handler, so the factory has nothing left to check.
>
> — `adr/0008-return-the-refusal-reason-from-the-transition-method.md, Decision outcome, abridged` · full text: [adr/0008-return-the-refusal-reason-from-the-transition-method.md](../adr/0008-return-the-refusal-reason-from-the-transition-method.md)

> Type names fixed by this breakdown, as `sad.md` §11 risk row 10 asked: the domain event is
> `ProductDiscontinued` in `ModularMonolith.Modules.Catalog.Domain.Events`; the module event is
> `ProductDiscontinuedModuleEvent(Guid ProductId)` in `ModularMonolith.Modules.Catalog.Contracts`; the
> service contract is `IProductCatalog` with one method `GetVerdictsAsync(IReadOnlyCollection<Guid>
> productIds, CancellationToken)`; the verdict type is `ProductVerdict`.
>
> — `tasks/_epic.md §Decisions this breakdown made, type names, abridged` · full text: [_epic.md](./_epic.md)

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

| Column | Type | Constraints | Change |
|---|---|---|---|
| `Status` | `integer` | NOT NULL; `0` active, `1` discontinued | updated to `1` |

Access: load one product by `Id`, tracked → `PK_products`.

— `data-model.md §Entities, table catalog.products, abridged` · full text: [data-model.md](../data-model.md)

## API contract

- `POST /api/v1/products/{id}/discontinue` (no body) → `204` · errors: `404 Catalog.ProductNotFound`, `409 Catalog.ProductAlreadyDiscontinued`, `500 Server.UnexpectedFailure`.
- On `500` after the save, the product is stored as discontinued and the module event is not published. A second request answers `409` and publishes nothing.
- A `204` does not promise that the orders are cancelled.

— `contracts/openapi.yaml, operationId discontinueProduct, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-04 — happy path, discontinuing a product

> **Given** an active product
> **When** the calling service discontinues it
> **Then** the system stores the product as discontinued and records that it was discontinued
>
> — `spec.md §5, AC-04, verbatim` · full text: [spec.md](../spec.md)

### AC-04b — domain invariant, discontinued is final

> **Given** a discontinued product
> **When** the calling service discontinues it again
> **Then** the system changes nothing and tells the calling service that the product is already
> discontinued
>
> — `spec.md §5, AC-04b, verbatim` · full text: [spec.md](../spec.md)

### AC-04c — error, discontinuing a product that does not exist

> **Given** a calling service naming a product the Catalog does not hold
> **When** it discontinues that product
> **Then** the system tells the calling service that the product was not found
>
> — `spec.md §5, AC-04c, verbatim` · full text: [spec.md](../spec.md)

### AC-16 — a failing domain-event handler fails the request

> **Given** a command whose change raises a domain event, and a handler for that event that fails
> **When** the calling service issues the command
> **Then** the change stays stored, the calling service is told the request failed, the failure is
> logged with the event's name and no personal data, and nothing delivers the event again. The
> first handler that fails stops the rest: a handler or an event still waiting behind it does not
> run. The calling service learns that the request failed and is given no business reason, and the
> command handler holds no code for this case (decided in `clarify` on 2026-12-22; it reverses the
> skeleton's earlier choice to run every handler, and `design` records that). The
> Catalog handler that publishes the module event is such a handler: when it fails, the product
> stays discontinued, the request reports failure, and Orders is never told
>
> — `spec.md §5, AC-16, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Add `DiscontinueProductCommand` and its flat handler: load by identifier or return `ProductNotFound`; call `product.Discontinue`; return its error unchanged; one `SaveChangesAsync` — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/`
- [x] Add beside it the domain-event handler for `ProductDiscontinued`: it takes `IEventBus` and publishes `new ProductDiscontinuedModuleEvent(productId)`. Name both types in full; use no alias
- [x] Add the `POST {id}/discontinue` action that returns 204 — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs`
- [x] Write the tests: the three outcomes, the published event, and a failing publisher — `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.UnitTests/`, `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/`, `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.ApiTests/`
- [x] The command handler holds no `IEventBus`, no try/catch and no code for a failed publish

## Edge cases

| Case | Behaviour |
|---|---|
| The product is not held | 404 `Catalog.ProductNotFound`; nothing changes; nothing is published |
| The product is already discontinued | 409 `Catalog.ProductAlreadyDiscontinued`; nothing changes; nothing is published |
| The publishing handler throws | 500 `Server.UnexpectedFailure`; the product stays discontinued; the event is never published; the failure is logged with the event's name |
| A repeat after that 500 | 409; nothing is published |
| No handler is registered for the module event | 204; the Catalog does not know whether anyone listens |

## Definition of Done

- [x] tests cover 204, 404 and 409 with the stored status asserted each time
- [x] a test with a recording `IEventBus` asserts exactly one `ProductDiscontinuedModuleEvent` with the product identifier
- [x] a test with a throwing publisher asserts 500, the fixed code, the stored status and the log entry
- [x] the command makes at most 2 database round trips before its commit
- [x] the Catalog references no Orders project
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
