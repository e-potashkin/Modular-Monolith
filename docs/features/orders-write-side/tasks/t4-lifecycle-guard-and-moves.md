---
id: T4
title: "Add the lifecycle guard and the confirm and cancel moves"
layer: "domain"
deps: ["T3"]
blocks: ["T9"]
acs: ["AC-05", "AC-05b", "AC-06"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Domain", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "M"
status: "todo"
step: ""
---
# T4 — Add the lifecycle guard and the confirm and cancel moves

## Place in the sequence

- **Blocked by:** T3 — Model the order aggregate · **Blocks:** T9 — Confirm and cancel an order · **Wave:** 2.
- **Lane:** shares `…Orders.Domain/Order.cs` with T3 — serialized behind it.

## Why (user story)

> **As a** calling service
> **I want** to confirm or cancel an order, and to be refused when the order's own state forbids it
> **So that** the order's state is decided by the order's rules rather than by my own bookkeeping
>
> — `spec.md §4, US-03, verbatim` · full text: [spec.md](../spec.md)

This task puts the lifecycle rule **on the aggregate**: one guard predicate holding the table of permitted moves, and the two named methods that raise their events.

## Inlined context

> One predicate, `IsValidTransition(OrderStatus target)`, holding the table of permitted moves, rather than a `CanConfirm()` / `CanCancel()` pair. A new state needs no new predicate. Guards never throw; the handler asks and returns the matching `OrderErrors` value.
>
> — `sad.md §8, Lifecycle guards row, verbatim` · full text: [sad.md](../sad.md)

> Confirmed and cancelled are both final, and every move out of either is blocked the same way. So is repeating a move already applied: confirming a confirmed order, cancelling a cancelled one, confirming a cancelled one and cancelling a confirmed one each leave the order as it is and tell the calling service that the order's state forbids the move.
>
> — `spec.md §5, AC-06 rationale, verbatim` · full text: [spec.md](../spec.md)

> **Hard rule:** Business-rule knowledge lives on the aggregate as a guard predicate. The handler calls the predicate and returns the matching error. **Business rules never throw**; handlers return `ErrorOr<T>`. Never inline a rule in a handler.
>
> — `.claude/rules/system-design.md, Domain model, abridged`

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Column | Type | Constraints | Change |
|---|---|---|---|
| `orders.Status` | `integer` | NOT NULL DEFAULT 0 | the property this task moves; the column lands in T5 |

— `data-model.md §Entities, table orders, abridged` · full text: [data-model.md](../data-model.md)

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-05 — US-03 — happy path, confirming an order

> **Given** an authenticated calling service and a placed order
> **When** it confirms that order
> **Then** the system records the order as confirmed and confirms the change to the calling service
>
> — `spec.md §5, AC-05, verbatim` · full text: [spec.md](../spec.md)

### AC-05b — US-03 — happy path, cancelling a placed order

> **Given** an authenticated calling service and a placed order
> **When** it cancels that order
> **Then** the system records the order as cancelled and confirms the change to the calling service
>
> — `spec.md §5, AC-05b, verbatim` · full text: [spec.md](../spec.md)

### AC-06 — US-03 — domain invariant, the lifecycle has no way back

> **Given** an order that is already confirmed, and an authenticated calling service
> **When** the calling service attempts to cancel the order
> **Then** the system blocks the change, leaves the order confirmed, and tells the calling service
> that a confirmed order can no longer be cancelled
>
> — `spec.md §5, AC-06, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add `IsValidTransition(OrderStatus target)` holding the full table of permitted moves — `…Orders.Domain/Order.cs`
- [ ] Add `Confirm(DateTimeOffset)` raising `OrderConfirmed` — same file
- [ ] Add `Cancel(DateTimeOffset)` raising `OrderCancelled` — same file
- [ ] Add `OrderConfirmed` and `OrderCancelled`, each carrying the identifier and the moment — `…Orders.Domain/`
- [ ] Unit tests over the whole transition table, including every refused move

## Edge cases

| Case | Behaviour |
|---|---|
| Cancel a confirmed order | `IsValidTransition` returns false. Nothing throws, nothing changes, no event is raised |
| Confirm an already confirmed order | Refused the same way — repeating an applied move is not a retry (AC-06) |
| Confirm a cancelled order, cancel a cancelled order | Both refused, same code path |
| A new state is added later | Only the transition table changes. No new predicate, no new handler branch |

## Definition of Done

- [ ] `IsValidTransition` returns the right answer for all nine source-target pairs, proved by a unit test per pair
- [ ] `Confirm` and `Cancel` raise their events only on a permitted move
- [ ] No guard throws; refusal is a `false` the handler reads
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
