---
id: T6
title: "Add a product through a flat handler and an open endpoint"
layer: "app"
deps: ["T5"]
blocks: ["T9"]
acs: ["AC-01", "AC-02", "AC-14"]
files_hint: ["src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/AddProduct", "src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1", "shared/ModularMonolith.Contracts/Catalog", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.UnitTests", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.ApiTests"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T6 — Add a product through a flat handler and an open endpoint

## Place in the sequence

- **Blocked by:** T5 — Create the Catalog module's initial migration · **Blocks:** T9 — Discontinue a product and publish the module event from a domain-event handler · **Wave:** 4 — after T5, so its integration tests run against the migrated schema.
- **Lane:** shares `Catalog.Api/Controllers/V1`, `shared/ModularMonolith.Contracts/Catalog` and the Catalog test projects with T7 and T9 — serialized: T6, then T7, then T9.

## Why (user story)

> **As a** calling service
> **I want** to add a product with a name and a price
> **So that** orders can be placed for it
>
> — `spec.md §4, US-01, verbatim` · full text: [spec.md](../spec.md)

This task delivers the whole story: a calling service adds a product and gets its identifier.

## Inlined context

> Name blank or longer than 200 characters, or price negative → refusal naming the wrong field and
> what it must be; nothing is read and nothing is stored. Shape valid → build an active product
> through the factory, which raises product added; store the product with one plain save; answer with
> the new product identifier.
>
> — `sad.md §6, «Add a product», abridged` · full text: [sad.md](../sad.md)

> Chosen: Transition method returns the reason — `Discontinue`, `Confirm` and `Cancel` return
> `ErrorOr<Success>`; the factory returns the aggregate directly. The handler cannot call the move
> without the check. Shape and range stay in the FluentValidation validator, which runs before the
> handler, so the factory has nothing left to check.
>
> — `adr/0008-return-the-refusal-reason-from-the-transition-method.md, Decision outcome, abridged` · full text: [adr/0008-return-the-refusal-reason-from-the-transition-method.md](../adr/0008-return-the-refusal-reason-from-the-transition-method.md)

> **Hard rule:** A handler never derives from a handler base class. Repeating steps in two handlers is
> accepted.
>
> — `spec.md §1, owner decisions of 2026-12-22, verbatim` · full text: [spec.md](../spec.md)

> Chosen: Opt out on the Catalog controller — the Catalog's controller carries `[AllowAnonymous]`,
> recorded in `security.md` and `AGENTS.md` as the third opt-out.
>
> — `adr/0014-open-every-catalog-endpoint-to-unauthenticated-callers.md, Decision outcome, abridged` · full text: [adr/0014-open-every-catalog-endpoint-to-unauthenticated-callers.md](../adr/0014-open-every-catalog-endpoint-to-unauthenticated-callers.md)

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
| `Id` | `uuid` | PK, app-generated (GUID v7) | inserted |
| `Name` | `character varying(200)` | NOT NULL, not unique | inserted |
| `Price` | `numeric` | NOT NULL, no precision, no scale | inserted |
| `Status` | `integer` | NOT NULL; `0` active, `1` discontinued | inserted |

— `data-model.md §Entities, table catalog.products, abridged` · full text: [data-model.md](../data-model.md)

## API contract

- `POST /api/v1/products` → `201` `AddProductResponse` {`id`} with a `Location` header · errors: `400` `ValidationProblemDetails` (`Name`, `Price`), `500 Server.UnexpectedFailure`.
- Request fields: `name` (string, 1 to 200 characters, not blank), `price` (number, minimum 0, parsed as a decimal).

— `contracts/openapi.yaml, operationId addProduct, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-01 — happy path, adding a product

> **Given** a calling service holding a product name and a price
> **When** it adds the product
> **Then** the system stores an active product, answers with the new product's identifier, and
> records that a product was added. A name another product already carries is accepted
>
> — `spec.md §5, AC-01, verbatim` · full text: [spec.md](../spec.md)

### AC-02 — error, an invalid product

> **Given** a calling service submitting a product with a blank name, a name longer than 200
> characters, or a negative price
> **When** it adds the product
> **Then** the system stores nothing and tells the calling service which field is wrong and what it
> must be
>
> — `spec.md §5, AC-02, verbatim` · full text: [spec.md](../spec.md)

### AC-14 — authorization, none by decision

> **Given** a calling service that presents no credentials
> **When** it uses any capability of the Catalog or of Orders
> **Then** the system serves it exactly as it serves any other caller, because both example modules
> opt out of authentication by a recorded decision; and a module capability that does not opt out
> still refuses an unauthenticated caller, because the skeleton's closed default is unchanged
>
> — `spec.md §5, AC-14, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Add `AddProductCommand`, `AddProductCommandValidator` (name not blank and at most 200 characters; price not negative) and `AddProductCommandHandler` — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/AddProduct/`
- [x] Write the handler flat: `Product.Add`, `repository.Add`, `unitOfWork.SaveChangesAsync`, return the identifier. No base class, no try/catch
- [x] Add `AddProductRequest` and `AddProductResponse` — `shared/ModularMonolith.Contracts/Catalog/`
- [x] Add `ProductsController` with `[AllowAnonymous]` on the class and the `POST` action that returns 201 with `Location` — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/`
- [x] Write validator tests — `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.UnitTests/`; handler and end-to-end tests — `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/`; controller and closed-default tests — `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.ApiTests/`

## Edge cases

| Case | Behaviour |
|---|---|
| Blank name, or whitespace only | 400; `errors.Name` says a product name is 1 to 200 characters; nothing stored |
| Name of 201 characters | 400 on `Name`; nothing stored. 200 characters is accepted |
| Negative price | 400 on `Price`; nothing stored. Price 0 is accepted |
| A name another product carries | 201; two products share the name |
| No credentials | 201, exactly as for any caller |
| A Catalog controller built on `ApiController` without `[AllowAnonymous]` | Still refused: the closed default is unchanged (kept `ClosedByDefaultTests`) |

## Definition of Done

- [x] an end-to-end test stores an active product, gets 201 with `id` and `Location`, and reads `ProductAdded` on the aggregate
- [x] validator tests cover blank, 200, 201 characters, price 0 and a negative price
- [x] a test proves a duplicate name is accepted
- [x] the closed-default test of the Catalog API project still passes
- [x] the handler has one `SaveChangesAsync`, no base class and no catch
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
