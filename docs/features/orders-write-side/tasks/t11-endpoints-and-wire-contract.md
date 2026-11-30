---
id: T11
title: "Expose the four endpoints and their wire contract"
layer: "ports"
deps: ["T8", "T9", "T10"]
blocks: ["T14", "T16"]
acs: ["AC-10"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Api", "shared/ModularMonolith.Contracts/Orders", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.ApiTests", ".claude/rules/security.md", "AGENTS.md"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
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

This task is the HTTP surface: four endpoints, the request and response records they bind, and the deliberate `[AllowAnonymous]` AC-10 keeps on every one of them.

## Inlined context

> **This is the example opting out, not the skeleton changing its mind.** The shared `ApiController` still carries `[Authorize]`, and an endpoint that inherits it still cannot be satisfied where no scheme is registered. What changes is that the Orders module is an *example*, and an example nobody can call teaches nothing. Every Orders endpoint therefore opts out, as the generated sample endpoint already did and for the same reason.
>
> — `spec.md §5, AC-10 rationale, abridged` · full text: [spec.md](../spec.md)

> **Hard rule:** Adding `[AllowAnonymous]`, or a controller on bare `ControllerBase`, is a deliberate decision that needs a human behind it — **not something to add to make a test pass**. AC-10 is that decision, taken by the repository's owner. Do not extend it to anything else.
>
> — `.claude/rules/security.md, abridged`

> `OrdersController.cs` `[AllowAnonymous]` by decision (AC-10); the base controller's `[Authorize]` is untouched. `shared/ModularMonolith.Contracts/Orders/` the public wire contract: requests and responses.
>
> — `sad.md §5, internal decomposition, abridged` · full text: [sad.md](../sad.md)

> **Wording to fix in the same change:** both `.claude/rules/security.md` and `AGENTS.md` describe the generated example endpoint as the *one* `[AllowAnonymous]` opt-out, deleted with the sample. AC-10 outdates that sentence in both files. Fix the wording here, where the code that contradicts it is written — not earlier.
>
> — `sad.md §11, deviation row, abridged` · full text: [sad.md](../sad.md)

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

- `POST /api/v1/orders` → `201 PlaceOrderResponse` + `Location` · `400`, `409`, `500`.
- `GET /api/v1/orders/{id}` → `200 OrderResponse` · `404`.
- `POST /api/v1/orders/{id}/confirm` → `204` · `404`, `409`.
- `POST /api/v1/orders/{id}/cancel` → `204` · `404`, `409`.
- **No `401` on any operation, and the document declares no security scheme** (AC-10).
- Wire records: `PlaceOrderRequest(Reference, Lines)`, `OrderLineRequest(ProductId, Quantity)`, `PlaceOrderResponse(Id)`, `OrderResponse(...)`, `OrderLineResponse(...)`.
- The sample's `PlaceOrderRequest` carried `PlacedOn`; **it is removed** — the moment is the system's (AC-01).

— `contracts/openapi.yaml, all four operations, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-10 — US-01 — no authentication and no authorization, by decision

> **Given** the service running with no authentication scheme registered
> **When** a caller places, confirms, cancels or reads an order
> **Then** the system serves the request and performs the action, because every Orders endpoint
> carries `[AllowAnonymous]`
>
> — `spec.md §5, AC-10, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Rewrite the wire records under `shared/ModularMonolith.Contracts/Orders/Requests/` and `Responses/`, one public type per file
- [ ] Rewrite `OrdersController` with the four actions, each returning `result.Match(..., Problem)` — `…Orders.Api/OrdersController.cs`
- [ ] **Keep `[AllowAnonymous]`** on the controller and rewrite the sample's comment to cite AC-10 as the deliberate decision, not the sample's temporary convenience — same file
- [ ] Fix the one-opt-out wording in `.claude/rules/security.md` and `AGENTS.md` — the example is no longer the exception that gets deleted
- [ ] Map no status code anywhere in the module
- [ ] **Keep `ClosedByDefaultTests` and its own `ClosedController` unchanged** — it proves the *shared kernel's* posture on a controller that does not opt out, which AC-10 does not touch. Only its sample marker goes (T16)
- [ ] Add an API test asserting all four Orders routes answer with **no** scheme registered — `…Orders.ApiTests/`
- [ ] **The two stand-in schemes part ways.** `EveryCallerScheme` (`…Orders.ApiTests/`) **stays** — `ClosedByDefaultTests` needs it to show an endpoint answering once a scheme is supplied. `ApiTestScheme` (`…Orders.IntegrationTests/`) exists only so the end-to-end test could call the Orders endpoint as an authenticated caller; with AC-10 nothing needs to, so **delete it** and the registration that uses it

## Edge cases

| Case | Behaviour |
|---|---|
| No authentication scheme is registered | **All four routes answer normally.** That is the point of AC-10 — the example is callable in a fresh checkout |
| A scheme *is* registered by a deployment | The four routes still answer without a token, because `[AllowAnonymous]` wins. A service wanting them closed deletes the attribute with the example |
| An endpoint that does **not** opt out, in this same host | Still raises with no scheme registered. `ClosedByDefaultTests` proves it on its own controller, and AC-10 does not weaken it |
| Any caller acts on an order it did not place | Allowed, and now without authenticating at all. The module models no owner — accepted for the example, and the first thing a real service must close |
| A handler returns several non-validation errors | Only the first is rendered. The module sidesteps it by returning one error at a time |
| A caller passes the identifier as a query string | Not supported. The identifier is a path segment; `security.md` forbids identifiers in query strings |

## Definition of Done

- [ ] All four routes exist and dispatch to their handlers
- [ ] Every Orders route carries `[AllowAnonymous]` and answers with no scheme registered — an API test proves it for all four
- [ ] `ClosedByDefaultTests` still passes unchanged: the shared controller's closed default is untouched
- [ ] `.claude/rules/security.md` and `AGENTS.md` no longer describe a single opt-out that is deleted with the sample
- [ ] The module maps no status code; every response comes from `ApiController`
- [ ] The wire records match `openapi.yaml` field for field
- [ ] An API test asserts a placement returns `201` with a `Location` header
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
