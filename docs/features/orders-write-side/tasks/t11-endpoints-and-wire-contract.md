---
id: T11
title: "Expose the four endpoints and their wire contract"
layer: "ports"
deps: ["T8", "T9", "T10"]
blocks: ["T14", "T16"]
acs: ["AC-10"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Api", "shared/ModularMonolith.Contracts/Orders", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.ApiTests"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---
# T11 — Expose the four endpoints and their wire contract

## Place in the sequence

- **Blocked by:** T8, T9, T10 — every handler it dispatches to · **Blocks:** T14 — latency and throughput · T16 — the sample-marker sweep · **Wave:** 6.
- **Lane:** own lane, spanning two projects — the module's `Api` and its own folder of the shared wire contract.

## Why (user story)

> **As a** calling service
> **I want** to place an order with the lines it should contain
> **So that** the order is recorded and I receive the identifier I can act on afterwards
>
> — `spec.md §4, US-01, verbatim` · full text: [spec.md](../spec.md)

This task is the HTTP surface: four endpoints, the request and response records they bind, and the closed-by-default posture restored by deleting the sample's `[AllowAnonymous]`.

## Inlined context

> Every Orders endpoint inherits the skeleton's closed-by-default posture from the shared `ApiController` and adds no opt-out anywhere. The module itself makes no authorization decision beyond that: it reads no claim, so there is nothing for it to decide about.
>
> — `spec.md §5, AC-10 rationale, verbatim` · full text: [spec.md](../spec.md)

> The one exception is the **generated example endpoint**, which carries `[AllowAnonymous]` so a freshly generated module is callable before a scheme exists. The attribute sits on the sample and is deleted with it; a real endpoint inherits the closed default.
>
> — `.claude/rules/security.md, verbatim`

> `OrdersController.cs` inherits `[Authorize]`; no `[AllowAnonymous]`. `shared/ModularMonolith.Contracts/Orders/` the public wire contract: requests and responses.
>
> — `sad.md §5, internal decomposition, abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** `ApiController` maps error type to status code, puts `code` in the `ProblemDetails` extensions and folds validation failures into `ValidationProblemDetails`. **Do not map status codes in a module.**
>
> — `AGENTS.md, Errors, verbatim`

> **Hard rule:** A module's presentation layer uses its own folder of `shared/ModularMonolith.Contracts` and no other module's. Nothing enforces that rule yet.
>
> — `AGENTS.md, rule 5, abridged`

> **Hard rule:** Never put an identifier or a token in a **query string**. Use a header or the body.
>
> — `.claude/rules/security.md, verbatim`

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

- `POST /api/v1/orders` → `201 PlaceOrderResponse` + `Location` · `400`, `401`, `409`, `500`.
- `GET /api/v1/orders/{id}` → `200 OrderResponse` · `401`, `404`.
- `POST /api/v1/orders/{id}/confirm` → `204` · `401`, `404`, `409`.
- `POST /api/v1/orders/{id}/cancel` → `204` · `401`, `404`, `409`.
- Wire records: `PlaceOrderRequest(Reference, Lines)`, `OrderLineRequest(ProductId, Quantity)`, `PlaceOrderResponse(Id)`, `OrderResponse(...)`, `OrderLineResponse(...)`.
- The sample's `PlaceOrderRequest` carried `PlacedOn`; **it is removed** — the moment is the system's (AC-01).

— `contracts/openapi.yaml, all four operations, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-10 — US-01 — authorization, an unauthenticated caller

> **Given** a caller the deployment's authentication scheme does not authenticate
> **When** it attempts any order action
> **Then** the system refuses the action and records no change
>
> — `spec.md §5, AC-10, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Rewrite the wire records under `shared/ModularMonolith.Contracts/Orders/Requests/` and `Responses/`, one public type per file
- [ ] Rewrite `OrdersController` with the four actions, each returning `result.Match(..., Problem)` — `…Orders.Api/OrdersController.cs`
- [ ] **Delete `[AllowAnonymous]`** so the controller inherits the closed default — same file
- [ ] Map no status code anywhere in the module
- [ ] Keep the existing closed-by-default API test and extend it to all four routes — `…Orders.ApiTests/ClosedByDefaultTests.cs`

## Edge cases

| Case | Behaviour |
|---|---|
| No authentication scheme is registered | `[Authorize]` has nothing to challenge with, so the request **raises** rather than returning 401. Deliberate: it names what is missing, where a 401 would read as a rejected token |
| An authenticated caller acts on an order it did not place | Allowed. The module models no owner — accepted for the example, and the first thing a real service must close |
| A handler returns several non-validation errors | Only the first is rendered. The module sidesteps it by returning one error at a time |
| A caller passes the identifier as a query string | Not supported. The identifier is a path segment; `security.md` forbids identifiers in query strings |

## Definition of Done

- [ ] All four routes exist and dispatch to their handlers
- [ ] No `[AllowAnonymous]` and no bare `ControllerBase` anywhere in the module — an API test proves it for every route
- [ ] The module maps no status code; every response comes from `ApiController`
- [ ] The wire records match `openapi.yaml` field for field
- [ ] An API test asserts a placement returns `201` with a `Location` header
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
