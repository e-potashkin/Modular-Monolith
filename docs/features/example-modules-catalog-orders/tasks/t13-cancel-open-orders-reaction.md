---
id: T13
title: "Cancel the open orders for a discontinued product in one save"
layer: "app"
deps: ["T1", "T12"]
blocks: ["T16", "T18", "T19", "T20"]
acs: ["AC-13", "AC-13b"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Application/ModuleEvents", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T13 — Cancel the open orders for a discontinued product in one save

## Place in the sequence

- **Blocked by:** T1 — Deliver module events through an in-memory event bus with a hosted reader · T12 — Place an order through the Catalog's service contract with a price snapshot on each line · **Blocks:** T16 — Prove both crossings and the migration pass end to end through the host · T18 — Rewrite AGENTS.md and the rule files to describe the two modules · T19 — Write the Catalog and Orders READMEs and mark the old spec superseded · T20 — Fail the build when a retired term reappears · **Wave:** 6 — it needs the event bus (T1), the module event record (T8, through T12) and the priced lines with their product index (T12).
- **Lane:** Orders lane, serialized last, after T12.

## Why (user story)

> **As a** calling service
> **I want** open orders for a discontinued product to be cancelled without my asking
> **So that** an order that is open when the Orders module reacts does not stay open for something
> that can no longer be sold
>
> — `spec.md §4, US-07, verbatim` · full text: [spec.md](../spec.md)

This task is the Orders half of the asynchronous crossing: the reaction to the module event.

## Inlined context

> Deliver product discontinued in a new scope. No idempotency key: a repeated delivery finds no open
> order and changes nothing. Load the open orders that carry the product — confirmed orders and orders
> without the product are not loaded. Cancel each loaded order through its transition method. The
> reaction fails → log the event type name and the handler type name; no retry and no dead-letter;
> every open order stays open. The reaction succeeds → store all the cancelled orders with one plain
> save, all or none.
>
> — `sad.md §6, «Open orders follow a discontinued product — the reaction», abridged` · full text: [sad.md](../sad.md)

> Chosen: One save for all the orders — load every open order that carries the product, call `Cancel`
> on each, save once. A reaction that fails leaves every order open.
>
> — `adr/0010-cancel-every-open-order-for-a-discontinued-product-in-one-save.md, Decision outcome, abridged` · full text: [adr/0010-cancel-every-open-order-for-a-discontinued-product-in-one-save.md](../adr/0010-cancel-every-open-order-for-a-discontinued-product-in-one-save.md)

> **Hard rule:** A handler never derives from a handler base class. Repeating steps in two handlers is
> accepted.
>
> — `spec.md §1, owner decisions of 2026-12-22, verbatim` · full text: [spec.md](../spec.md)

> A module-event handler is registered by the shared kernel from the module assemblies, the same way
> mediator handlers are. A module writes no registration line for it.
>
> — `sad.md §5, tactical decisions, verbatim` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Access pattern | Index |
|---|---|
| load the open orders that carry one product, tracked, with their lines | `IX_order_lines_ProductId` finds the lines, `PK_orders` reaches each order, and the read filters `Status` on those rows |
| update `orders.orders.Status` to `2` for every loaded order, in one save | — |

No schema change.

— `data-model.md §Entities, orders.orders access patterns, abridged` · full text: [data-model.md](../data-model.md)

## API contract

Internal — no API surface. The handler consumes `ProductDiscontinuedModuleEvent(Guid ProductId)` from `ModularMonolith.Modules.Catalog.Contracts`. A calling service sees the result through `GET /api/v1/orders/{id}`: `status` becomes `cancelled`.

— `contracts/events.md §What the consumer does, abridged` · full text: [events.md](../contracts/events.md)

## Acceptance criteria

### AC-13 — cross-context, open orders follow a discontinued product

> **Given** four orders — two open orders carrying a product, a confirmed order carrying the same
> product, and an open order that does not carry it
> **When** the calling service discontinues that product
> **Then** within the time §6 sets, both of the first two orders are cancelled and each records the
> move, the other two are unchanged, and the Catalog did this without knowing that Orders exists: a
> domain-event handler in the Catalog turned the recorded fact into a module event and handed it to
> the event bus. An order placed while the product was being discontinued can miss the reaction and
> stay open, and an open order can be confirmed before the reaction reaches it; the owner accepted
> both (§1)
>
> — `spec.md §5, AC-13, verbatim` · full text: [spec.md](../spec.md)

### AC-13b — domain invariant, the Catalog's change does not wait for Orders

> **Given** a product carried by open orders
> **When** the calling service discontinues it and the Orders module's reaction fails or the
> process stops before the reaction runs
> **Then** the product is still discontinued, the calling service was told the discontinuation
> succeeded, every one of the open orders stays open, the failure is logged, and nothing repairs
> them later. The reaction cancels all the open orders that carry the product with one plain save,
> or none of them. The
> owner accepted both losses: the event bus delivers a module event after the publishing request
> has answered, so neither a reaction that fails nor a process that stops can reach the calling
> service
>
> — `spec.md §5, AC-13b, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Add a flat `IModuleEventHandler<ProductDiscontinuedModuleEvent>`: one query for the placed orders that have a line with the product, with their lines; call `order.Cancel` on each; one `SaveChangesAsync` — `src/Modules/Orders/ModularMonolith.Modules.Orders.Application/ModuleEvents/ProductDiscontinued/`
- [x] Write no registration line: the kernel registers module-event handlers from the module assemblies (T1)
- [x] Hold no try/catch in the handler. The hosted reader logs a failure
- [x] Write integration tests that publish the event on the real bus and poll for the result — `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/`; a unit test for the selection — `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests/`

## Edge cases

| Case | Behaviour |
|---|---|
| Two open orders carry the product, one confirmed order carries it, one open order does not | The first two are cancelled and each raises `OrderCancelled`; the other two are unchanged |
| The event is delivered twice | The second delivery loads no order and changes nothing |
| The save fails | No order is cancelled: all or none. The reader logs the failure; nothing retries |
| No open order carries the product | No save is needed; nothing is logged at error level |
| An order is confirmed between the load and the save | Accepted: the race can store both moves (ADR-0007, ADR-0010) |

## Definition of Done

- [x] the four-order test of AC-13 passes by polling within 5 s, with no assertion on the order of events
- [x] a test delivers the event twice and asserts no change on the second delivery
- [x] a test with a failing save asserts every order stays open and one log entry with type names only
- [x] a test asserts the reaction uses one save for all the orders
- [x] the handler has no base class and no catch
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
