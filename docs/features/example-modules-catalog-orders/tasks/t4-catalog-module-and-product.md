---
id: T4
title: "Scaffold the Catalog module and model the Product aggregate"
layer: "domain"
deps: ["T3"]
blocks: ["T5"]
acs: ["AC-15", "AC-04b"]
files_hint: ["src/Modules/Catalog", "ModularMonolith.slnx", "src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj", "solution-filters/Catalog.slnf"]
owner: "Eugene Potashkin"
estimate: "L"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T4 — Scaffold the Catalog module and model the Product aggregate

## Place in the sequence

- **Blocked by:** T3 — Stop domain-event dispatch at the first failure and delete the follow-up machinery from the kernel · **Blocks:** T5 — Create the Catalog module's initial migration · **Wave:** 2 — after T3, because a generated module must not use the deleted kernel types.
- **Lane:** own lane. It creates `src/Modules/Catalog/`, which T5 to T9 extend.

## Why (user story)

> **As a** module author
> **I want** the example modules to show a readable domain model, a flat handler and both ways one
> module reaches another
> **So that** I can copy them into my own module without copying machinery I do not need
>
> — `spec.md §4, US-08, verbatim` · full text: [spec.md](../spec.md)

This task gives the module author the first of the two modules: a readable aggregate with one factory and one transition method.

## Inlined context

> `src/Modules/Catalog/` — NEW, upstream, knows nothing about Orders. `Domain/`: `Entities/` Product,
> ProductStatus · `Events/` · `Errors/`. `Application/`: `Commands/AddProduct` ·
> `Commands/DiscontinueProduct` (the command handler, and beside it the domain-event handler that
> publishes the module event) · `Queries/GetProduct` · `Queries/ListProducts` · the implementation of
> the service contract. `Infrastructure/Persistence/`: CatalogDbContext, ProductConfiguration,
> `Migrations/`. `Contracts/`: the service contract, its verdict type, the module event — no project
> reference. `Api/`: `Controllers/V1/` · CatalogModule. `tests/`: UnitTests · IntegrationTests ·
> ApiTests.
>
> — `sad.md §5, internal decomposition, block «src/Modules/Catalog», abridged` · full text: [sad.md](../sad.md)

> Chosen: Transition method returns the reason — `Discontinue`, `Confirm` and `Cancel` return
> `ErrorOr<Success>`; the factory returns the aggregate directly. The handler cannot call the move
> without the check. Shape and range stay in the FluentValidation validator, which runs before the
> handler, so the factory has nothing left to check.
>
> — `adr/0008-return-the-refusal-reason-from-the-transition-method.md, Decision outcome, abridged` · full text: [adr/0008-return-the-refusal-reason-from-the-transition-method.md](../adr/0008-return-the-refusal-reason-from-the-transition-method.md)

> Where a criterion says the system records that something happened, the aggregate raises a domain
> event for it and nothing more is required — no handler, no log entry and no stored row — unless a
> criterion names one.
>
> — `spec.md §5, «Reading "records"», abridged` · full text: [spec.md](../spec.md)

> Type names fixed by this breakdown, as `sad.md` §11 risk row 10 asked: the domain event is
> `ProductDiscontinued` in `ModularMonolith.Modules.Catalog.Domain.Events`; the module event is
> `ProductDiscontinuedModuleEvent(Guid ProductId)` in `ModularMonolith.Modules.Catalog.Contracts`; the
> service contract is `IProductCatalog` with one method `GetVerdictsAsync(IReadOnlyCollection<Guid>
> productIds, CancellationToken)`; the verdict type is `ProductVerdict`.
>
> — `tasks/_epic.md §Decisions this breakdown made, type names, abridged` · full text: [_epic.md](./_epic.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes in this task. It maps `Product` in `ProductConfiguration` (table `products`, schema `catalog`, `Name` max length 200, index on `Name`, `Id`) and writes no migration; T5 creates it. Until then the integration tests build the schema from the model.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-15 — the modules teach the simple shape

> **Given** a module author reading either example module
> **When** they open any command handler and the aggregate it changes
> **Then** they find the whole use case in one method with no handler base class, one plain save,
> no report of failed follow-up work and no handling of a concurrency failure. One step lives
> outside the command handler, and it is stated rather than hidden: discontinuing a product stores
> the change in the handler, and a domain-event handler beside it publishes the module event. The
> aggregate is
> built through one factory and changed only through transition methods; and the conventions table
> in the repository's rule set names where each of these is shown
>
> — `spec.md §5, AC-15, verbatim` · full text: [spec.md](../spec.md)

### AC-04b — domain invariant, discontinued is final

> **Given** a discontinued product
> **When** the calling service discontinues it again
> **Then** the system changes nothing and tells the calling service that the product is already
> discontinued
>
> — `spec.md §5, AC-04b, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Run `./new-module Catalog --entity Product`. It writes the eight projects, the solution entries, the host references and `solution-filters/Catalog.slnf`
- [x] Delete every generated file that carries `// SAMPLE: delete this file`, and every sample test. The generated sample handler does not compile after T3; do not repair it, replace it
- [x] Add `Product` (private constructor for EF, `private set` properties), `ProductStatus` (`Active = 0`, `Discontinued = 1`) — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Entities/`
- [x] Add the factory `Product.Add(name, price)`: it returns the `Product` directly, checks nothing and raises `ProductAdded`
- [x] Add the transition method `Product.Discontinue(occurredOn)`: it returns `ErrorOr<Success>`; it sets the status and raises `ProductDiscontinued`, or returns `ProductErrors.ProductAlreadyDiscontinued` and changes nothing
- [x] Add `ProductAdded`, `ProductDiscontinued` — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Events/`; add `ProductErrors` with `ProductNotFound` (NotFound, code `Catalog.ProductNotFound`) and `ProductAlreadyDiscontinued` (Conflict, code `Catalog.ProductAlreadyDiscontinued`) — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Errors/`
- [x] Add `CatalogDbContext` and `ProductConfiguration` — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/`; keep `CatalogModule` — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/`
- [x] Write unit tests for the factory and the transition method — `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.UnitTests/`; keep one mapping test — `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/`

## Edge cases

| Case | Behaviour |
|---|---|
| `Discontinue` on a discontinued product | Returns `Catalog.ProductAlreadyDiscontinued`; the status does not change; no event is raised |
| `Product.Add` with a blank name or a negative price | The factory accepts it. The validator of T6 refuses it before the factory runs |
| A sample marker stays in `src/` | Boundary rule R6 (`SampleMarkerTests`) fails the build |
| The entity name equals the module name | Not the case here: module `Catalog`, entity `Product` |

## Definition of Done

- [x] unit tests for `Product.Add` and `Product.Discontinue` pass, including the refused second move
- [x] the host discovers the Catalog module; `SampleMarkerTests` and the boundary suite pass
- [x] `Catalog.Contracts` has zero project references
- [x] `dotnet test --solution ModularMonolith.slnx` passes
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
