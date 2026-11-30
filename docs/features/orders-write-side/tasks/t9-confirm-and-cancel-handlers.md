---
id: T9
title: "Confirm and cancel an order under the guard and the concurrency token"
layer: "app"
deps: ["T4", "T8"]
blocks: ["T11", "T12"]
acs: ["AC-05", "AC-05b", "AC-06", "AC-06b", "AC-07"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Application", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---
# T9 — Confirm and cancel an order under the guard and the concurrency token

## Place in the sequence

- **Blocked by:** T4 — lifecycle guard · T8 — error catalog and the placement path · **Blocks:** T11 — endpoints · T12 — concurrency tests · **Wave:** 5.
- **Lane:** shares the `Orders/` application folder with T8 and T10 — serialized behind T8, which writes `OrderErrors`.

## Why (user story)

> **As a** calling service
> **I want** to confirm or cancel an order, and to be refused when the order's own state forbids it
> **So that** the order's state is decided by the order's rules rather than by my own bookkeeping
>
> — `spec.md §4, US-03, verbatim` · full text: [spec.md](../spec.md)

This task writes the two handlers: each loads the order tracked, asks the aggregate's guard, and lets the concurrency token decide a race.

## Inlined context

> The module reads the order by its identifier, tracked. No such order gives a not-found answer with nothing written. Otherwise the module asks the aggregate whether the move is allowed from this state: a forbidden move is refused and the order is left as it is; an allowed move applies the named method, raises its event, saves, and the database update is written against the version the order was read at.
>
> — `sad.md §6, flow 4, abridged` · full text: [sad.md](../sad.md)

> **ADR-0003 decision:** refuse the losing transition with `xmin` rather than retrying it. On conflict the handler returns `OrderErrors.OrderChangedConcurrently` and does **not** retry.
>
> — `adr/0003-refuse-the-losing-transition-with-xmin.md, decision, abridged`

> **Do not add a retry here.** A transition that loses the race returns a conflict and does not retry, because the winner's change may have made the move invalid — AC-06b requires the loser to be told to read again. *Resolved 2026-11-30:* this was recorded as a deviation from `.claude/rules/database.md`; that rule now asks first whether a write needs a token at all, and names this transition as its worked do-not-retry case, so the two agree.
>
> — `sad.md §11, deviation row, verbatim` · full text: [sad.md](../sad.md)

> The order carries a version the service keeps and the calling service never sees. Confirming and cancelling carry the order's identifier and nothing else; the loser's store fails because the version moved on.
>
> — `spec.md §5, AC-06b rationale, verbatim` · full text: [spec.md](../spec.md)

> **Hard rule:** A command that mutates an order loads it through `GetTrackingQueryable()`, mutates through a named aggregate method, and saves through the module's `IUnitOfWork` — tracked, so EF sees the change and the dispatcher finds the aggregate in the `ChangeTracker`.
>
> — `sad.md §8, Persistence access row, verbatim` · full text: [sad.md](../sad.md)

> **Hard rule:** Never inline a rule in a handler. The handler calls the predicate and returns the matching error.
>
> — `.claude/rules/system-design.md, Domain model, abridged`

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Column | Type | Constraints | Change |
|---|---|---|---|
| `orders.Status` | `integer` | NOT NULL | written on a permitted move |
| `orders.xmin` | `xid` | system column | the concurrency token the update matches on; never exposed |

— `data-model.md §Entities, table orders, abridged` · full text: [data-model.md](../data-model.md)

## API contract

- `POST /api/v1/orders/{id}/confirm` → `204` · errors: `404 Orders.OrderNotFound`, `409 Orders.StateTransitionNotAllowed`, `409 Orders.OrderChangedConcurrently`.
- `POST /api/v1/orders/{id}/cancel` → `204` · the same three errors.
- **No request body.** The caller sends the identifier and nothing else.

— `contracts/openapi.yaml, operationIds confirmOrder + cancelOrder, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-05 — US-03 — happy path, confirming an order

> **Given** a calling service and a placed order
> **When** it confirms that order
> **Then** the system records the order as confirmed and confirms the change to the calling service
>
> — `spec.md §5, AC-05, verbatim` · full text: [spec.md](../spec.md)

### AC-05b — US-03 — happy path, cancelling a placed order

> **Given** a calling service and a placed order
> **When** it cancels that order
> **Then** the system records the order as cancelled and confirms the change to the calling service
>
> — `spec.md §5, AC-05b, verbatim` · full text: [spec.md](../spec.md)

### AC-06 — US-03 — domain invariant, the lifecycle has no way back

> **Given** an order that is already confirmed, and a calling service
> **When** the calling service attempts to cancel the order
> **Then** the system blocks the change, leaves the order confirmed, and tells the calling service
> that a confirmed order can no longer be cancelled
>
> — `spec.md §5, AC-06, verbatim` · full text: [spec.md](../spec.md)

### AC-06b — US-03 — domain invariant, two transitions racing on one order

> **Given** a placed order and two calling services
> **When** one confirms it and the other cancels it at the same time
> **Then** exactly one of the two takes effect, the other is told the order changed underneath it
> and must be read again, and the order ends in one of the two states rather than in both
>
> — `spec.md §5, AC-06b, verbatim` · full text: [spec.md](../spec.md)

### AC-07 — US-03 — error, acting on an order that does not exist

> **Given** a calling service
> **When** it attempts to confirm or cancel an identifier that names no order
> **Then** the system makes no change and tells the calling service that the order was not found
>
> — `spec.md §5, AC-07, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add `ConfirmOrderCommand` and `CancelOrderCommand`, each carrying only the identifier — `…Orders.Application/Commands/<UseCase>/` or `Queries/<UseCase>/`
- [ ] Add their validators for the identifier's shape — same folder
- [ ] Write both handlers: tracked load, guard ask, named move, save — same folder
- [ ] Catch `DbUpdateConcurrencyException` and return `OrderErrors.OrderChangedConcurrently`. **Do not retry**
- [ ] Add the `[LoggerMessage]` warnings, identifiers and codes only

## Edge cases

| Case | Behaviour |
|---|---|
| The identifier names no order | `Orders.OrderNotFound`. Nothing is written |
| Cancel a confirmed order | `Orders.StateTransitionNotAllowed`. The order stays confirmed |
| Confirm an already confirmed order | The same refusal. Repeating an applied move is not a retry |
| Two transitions racing | One commits; the other's update matches no row and returns `Orders.OrderChangedConcurrently` |
| A caller decided from a reading taken long ago, and nothing raced | It still wins. Nothing it sends says which version it decided about — an accepted cost, named in AC-06b |
| A handler fails after a transition commits | Reported as a failure. The order carries **no** mark — `FollowUpPending` is the placement path's, and finding 5 of the API sync report leaves this for `specify` |

## Definition of Done

- [ ] An integration test confirms a placed order and asserts the stored status
- [ ] An integration test cancels a placed order and asserts the stored status
- [ ] A test for each refused transition asserts the error and that the order did not move
- [ ] A test asserts an unknown identifier returns `Orders.OrderNotFound` and writes nothing
- [ ] Neither handler retries on a concurrency conflict
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
