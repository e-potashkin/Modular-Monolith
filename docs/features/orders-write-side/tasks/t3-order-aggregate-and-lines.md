---
id: T3
title: "Model the order aggregate, its lines and its placement event"
layer: "domain"
deps: []
blocks: ["T4", "T5", "T7"]
acs: ["AC-01", "AC-03", "AC-11"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Domain", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---
# T3 — Model the order aggregate, its lines and its placement event

## Place in the sequence

- **Blocked by:** nothing · **Blocks:** T4 — lifecycle guard · T5 — lifecycle columns and migration · T7 — placement validator · **Wave:** 1, the domain depends on nothing swappable.
- **Lane:** own lane. The Domain project is touched by T3 and T4 only, and T4 waits on this one.

## Why (user story)

> **As a** calling service
> **I want** to place an order with the lines it should contain
> **So that** the order is recorded and I receive the identifier I can act on afterwards
>
> — `spec.md §4, US-01, verbatim` · full text: [spec.md](../spec.md)

This task builds what an order *is*: the aggregate, its read-only line collection, the static factory that guards construction, and the placement event carrying the lines.

## Inlined context

> The module models one aggregate — an order owning a read-only collection of order lines, built through a static factory, moving through `placed → confirmed | cancelled` … Identifiers are GUID version 7 from `Guid.CreateVersion7()`, assigned in the application, never by the database.
>
> — `sad.md §1 and §8, abridged` · full text: [sad.md](../sad.md)

> `Order.cs` aggregate root; factory `Place()`, named moves `Confirm()`/`Cancel()`, guard `IsValidTransition(target)`, lines as `IReadOnlyCollection<OrderLine>`. `OrderLine.cs` owned value: product identifier + quantity. `OrderStatus.cs` placed | confirmed | cancelled. `OrderPlaced.cs` carries the line set (ADR-0005).
>
> — `sad.md §5, internal decomposition, abridged` · full text: [sad.md](../sad.md)

> **ADR-0005 decision:** carry the order's lines on `OrderPlaced` only. Step 8's stock projection needs them, and guessing small is expensive once an event crosses a module boundary.
>
> — `adr/0005-carry-order-lines-on-order-placed.md, decision, abridged`

> **Hard rule:** Construction goes through a static factory with a private parameterless constructor for EF. New construction guards belong in the factory, not in each caller. Child collections are exposed as `IReadOnlyCollection<T>`; mutation goes through the root. **Business rules never throw**.
>
> — `.claude/rules/system-design.md, Domain model, abridged`

> **Hard rule:** The domain layer references no library that can be swapped. It does not reference the mediator or the ORM. An architecture test enforces both.
>
> — `AGENTS.md, rule 8, verbatim`

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Column | Type | Constraints | Change |
|---|---|---|---|
| `orders.Id` | `uuid` | PK, app-generated GUID v7 | read-only (exists) |
| `orders.Reference` | `varchar(64)` | NOT NULL | read-only (exists) |
| `orders.PlacedOn` | `timestamptz` | NOT NULL | read-only (exists) |
| `orders.FollowUpPending` | `boolean` | NOT NULL DEFAULT false | the property this task adds; the column lands in T5 |
| `order_lines.ProductId` / `.Quantity` | `uuid` / `integer` | PK part / NOT NULL | the value this task models; the table lands in T6 |

This task writes **no mapping and no migration** — it models the types. T5 and T6 map them.

— `data-model.md §Entities, abridged` · full text: [data-model.md](../data-model.md)

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-01 — US-01 — happy path

> **Given** an authenticated calling service
> **When** it places an order carrying at least one order line and a caller reference it has not
> used before
> **Then** the system records the order as placed, with its lines and the moment the system placed
> it, and returns the order's identifier to the calling service
>
> — `spec.md §5, AC-01, verbatim` · full text: [spec.md](../spec.md)

### AC-03 — US-01 — domain invariant, an order needs at least one line

> **Given** an authenticated calling service
> **When** it places an order carrying no order lines
> **Then** the system blocks the placement, records no order, and tells the calling service that an
> order needs at least one order line
>
> — `spec.md §5, AC-03, verbatim` · full text: [spec.md](../spec.md)

### AC-11 — US-01 — cross-context, identifiers this module does not own

> **Given** an authenticated calling service placing an order whose order lines name products this
> service does not contain
> **When** the order is placed
> **Then** the system records the order against those identifiers without resolving them, and
> without reading any other module's data
>
> — `spec.md §5, AC-11, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Rewrite `Order` — private setters, `IReadOnlyCollection<OrderLine> Lines`, `OrderStatus Status`, `bool FollowUpPending`, private parameterless constructor for EF — `…Orders.Domain/Order.cs`
- [ ] Static factory `Place(reference, lines, placedOn)` that refuses an empty line set and raises `OrderPlaced` carrying the lines — same file
- [ ] Named methods `MarkFollowUpPending()` / `ClearFollowUpPending()`, so no handler ever assigns the property — same file
- [ ] Add `OrderLine` as a value compared by content — `…Orders.Domain/OrderLine.cs`
- [ ] Add `OrderStatus` — `placed | confirmed | cancelled` — `…Orders.Domain/OrderStatus.cs`
- [ ] Rewrite `OrderPlaced` to carry the identifier, the moment and the line set — `…Orders.Domain/OrderPlaced.cs`
- [ ] Unit tests with no database, asserting the factory's guard and the raised event's contents

## Edge cases

| Case | Behaviour |
|---|---|
| `Place` called with an empty line set | Refused. AC-03 is a domain invariant, so the factory holds it — not only the validator |
| A product identifier naming nothing real | Recorded as given. The module resolves nothing and reads no other module's data (AC-11) |
| A caller tries to add a line to `Lines` | Does not compile — the collection is `IReadOnlyCollection<T>` and mutation goes through the root |
| A handler tries to assign `Status` or `FollowUpPending` | Does not compile — private setters, named methods only |

## Definition of Done

- [ ] `Order.Place` returns an aggregate carrying its lines, its `placed` status and one `OrderPlaced` event
- [ ] A unit test asserts `Place` with no lines is refused and raises no event
- [ ] A unit test asserts `OrderPlaced` carries the line set, per ADR-0005
- [ ] No file in `…Orders.Domain` references the mediator or the ORM; the architecture test proves it
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
