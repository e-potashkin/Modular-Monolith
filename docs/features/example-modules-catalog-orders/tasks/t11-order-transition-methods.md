---
id: T11
title: "Return the refusal reason from Order.Confirm and Order.Cancel"
layer: "domain"
deps: ["T10"]
blocks: ["T12"]
acs: ["AC-09", "AC-10", "AC-11", "AC-15"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs", "src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Errors/OrderErrors.cs", "src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/ConfirmOrder", "src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/CancelOrder", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T11 — Return the refusal reason from Order.Confirm and Order.Cancel

## Place in the sequence

- **Blocked by:** T10 — Remove the caller reference, the follow-up mark and the concurrency token from Orders · **Blocks:** T12 — Place an order through the Catalog's service contract with a price snapshot on each line · **Wave:** 3 — after T10 removes the concurrency catch from the same two handlers.
- **Lane:** Orders lane, serialized between T10 and T12.

## Why (user story)

> **As a** calling service
> **I want** to confirm or cancel a placed order
> **So that** the order reaches a final state
>
> — `spec.md §4, US-05, verbatim` · full text: [spec.md](../spec.md)

This task makes the two moves read as the convention: the aggregate decides and gives the reason, the handler returns it.

## Inlined context

> Load the order by identifier. Not held → order not found. Already confirmed or cancelled → the
> transition method refuses and returns the reason; nothing is stored. Open → the transition method
> makes the move and raises the domain event; store the order with one plain save. Two moves that race
> can both be stored (ADR-0007).
>
> — `sad.md §6, «Confirm or cancel an order», abridged` · full text: [sad.md](../sad.md)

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
| `Status` | `integer` | NOT NULL; `0` placed, `1` confirmed, `2` cancelled | updated |

Access: load one order by `Id`, tracked, with its lines → `PK_orders`. No schema change.

— `data-model.md §Entities, table orders.orders, abridged` · full text: [data-model.md](../data-model.md)

## API contract

- `POST /api/v1/orders/{id}/confirm` and `POST /api/v1/orders/{id}/cancel` (no body) → `204` · errors: `404 Orders.OrderNotFound`, `409 Orders.StateTransitionNotAllowed`.

— `contracts/openapi.yaml, operationId confirmOrder and cancelOrder, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-09 — happy path, confirming or cancelling an order

> **Given** an open order
> **When** the calling service confirms it, or cancels it
> **Then** the system stores the order as confirmed, or as cancelled, and records the move
>
> — `spec.md §5, AC-09, verbatim` · full text: [spec.md](../spec.md)

### AC-10 — domain invariant, confirmed and cancelled are final

> **Given** an order that is confirmed or cancelled
> **When** the calling service confirms it or cancels it
> **Then** the system changes nothing and tells the calling service that the order cannot make that
> move from its current state
>
> — `spec.md §5, AC-10, verbatim` · full text: [spec.md](../spec.md)

### AC-11 — error, acting on an order that does not exist

> **Given** a calling service naming an order the module does not hold
> **When** it confirms or cancels that order
> **Then** the system tells the calling service that the order was not found
>
> — `spec.md §5, AC-11, verbatim` · full text: [spec.md](../spec.md)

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

## Checklist

- [x] Change `Order.Confirm` and `Order.Cancel` to return `ErrorOr<Success>`: make the move and raise the event, or return `OrderErrors.StateTransitionNotAllowed` and change nothing. Remove the public `IsValidTransition` — `src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs`
- [x] Rewrite `ConfirmOrderCommandHandler` flat: load or `OrderNotFound`; call `order.Confirm`; return its error unchanged; one `SaveChangesAsync` — `src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/ConfirmOrder/`
- [x] Write `CancelOrderCommandHandler` the same way, by copying the steps. No shared base class and no shared helper class — `src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/CancelOrder/`
- [x] Rewrite the lifecycle unit tests against the returned value, and the handler tests — `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests/`, `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/`

## Edge cases

| Case | Behaviour |
|---|---|
| Confirm a confirmed order, or cancel a cancelled one | 409 `Orders.StateTransitionNotAllowed`; nothing is stored; no event is raised |
| Confirm a cancelled order, or cancel a confirmed one | The same 409 |
| An order the module does not hold | 404 `Orders.OrderNotFound` |
| A refused move | No `SaveChangesAsync` call |
| Two moves race | Both can be stored; there is no catch (ADR-0007) |

## Definition of Done

- [x] unit tests cover every pair of current state and move
- [x] handler tests cover the open, final and not-found branches, with the stored status asserted
- [x] neither handler mentions `IsValidTransition`, a base class or a catch
- [x] each command makes at most 2 database round trips before its commit
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
