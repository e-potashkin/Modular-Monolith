---
id: T10
title: "Read one order back through a projected query"
layer: "app"
deps: ["T8"]
blocks: ["T11"]
acs: ["AC-08", "AC-09"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Application", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "M"
status: "done"
step: "COMMIT"
---
# T10 — Read one order back through a projected query

## Place in the sequence

- **Blocked by:** T8 — the error catalog and something to read · **Blocks:** T11 — endpoints · **Wave:** 5.
- **Lane:** shares the `Orders/` application folder with T8 and T9 — serialized behind T8.

## Why (user story)

> **As a** calling service
> **I want** to fetch one order by its identifier and see its lines and current state
> **So that** I can confirm what was recorded without reading another module's data
>
> — `spec.md §4, US-04, verbatim` · full text: [spec.md](../spec.md)

This task writes the only query in the feature: one order by identifier, projected into its DTO before anything materialises.

## Inlined context

> The query takes no validator and changes nothing, however often it is called. The module reads by identifier, untracked, projected into the response shape, and the database selects only the columns the response carries.
>
> — `sad.md §6, flow 6, abridged` · full text: [sad.md](../sad.md)

> The one query reads through `GetQueryable()` — untracked — and projects straight into its DTO, so the SQL fetches only the columns the response carries and no EF entity is ever serialised. That split is the module's worked instance of CQRS at the persistence seam, and `performance.md` requires it for the read path.
>
> — `sad.md §5, "How a handler reaches data", verbatim` · full text: [sad.md](../sad.md)

> The unfinished-follow-up fact is returned because a calling service that met AC-13b's failure needs some way to watch the order reach a healthy state. That fact bears on the placement path alone — an order whose follow-up work is unfinished can still be confirmed, cancelled and read.
>
> — `spec.md §5, AC-08 rationale, verbatim` · full text: [spec.md](../spec.md)

> **Hard rule:** **Queries never mutate.** No last-accessed stamps, no lazy creation on read, no side effects. Validators are for commands. A query takes no validator.
>
> — `.claude/rules/system-design.md, CQRS discipline, abridged`

> **Hard rule:** Never `SELECT *`, and never materialise a whole entity when the query needs three columns. Project. A DTO carries only the fields the consumer needs. Never serialise an EF entity.
>
> — `.claude/rules/performance.md, abridged`

> **Implementation note:** `orders.Status` is an `integer` column and a **string** on the wire. The projection must map it, or the host must register `JsonStringEnumConverter`. One of the two has to happen here.
>
> — `contracts/api-sync-report.md, finding 4, abridged`

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Column | Type | Constraints | Change |
|---|---|---|---|
| `orders.Id` / `.Reference` / `.PlacedOn` / `.Status` / `.FollowUpPending` | — | — | read-only, projected |
| `order_lines.ProductId` / `.Quantity` | — | — | read-only, projected |

Latency target: **p95 ≤ 100 ms** for this read (`spec.md` §6). Nothing is written on either branch.

— `data-model.md §Entities + §Indexes, abridged` · full text: [data-model.md](../data-model.md)

## API contract

- `GET /api/v1/orders/{id}` → `200 OrderResponse` · errors: `404 Orders.OrderNotFound`.
- Response fields: `id`, `reference`, `status` (`placed | confirmed | cancelled`), `placedOn`, `followUpPending`, `lines[].productId`, `lines[].quantity`.

— `contracts/openapi.yaml, operationId getOrder, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-08 — US-04 — happy path, reading an order back

> **Given** a calling service and a recorded order
> **When** it fetches that order by its identifier
> **Then** the system returns the order's lines as product identifiers and quantities, its caller
> reference, its current lifecycle state, the moment the system placed it, and whether its
> follow-up work is still unfinished, and changes nothing
>
> — `spec.md §5, AC-08, verbatim` · full text: [spec.md](../spec.md)

### AC-09 — US-04 — error, reading an order that does not exist

> **Given** a calling service
> **When** it fetches an identifier that names no order
> **Then** the system tells the calling service that the order was not found, and changes nothing
>
> — `spec.md §5, AC-09, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add `GetOrderQuery` as a positional record carrying the identifier — **no validator** — `…Orders.Application/Queries/GetOrder/GetOrderQuery.cs`
- [ ] Add the response DTO carrying exactly the seven facts above — `…Orders.Application/Commands/<UseCase>/` or `Queries/<UseCase>/`
- [ ] Write `GetOrderQueryHandler` projecting through `GetQueryable()` before materialising — same folder
- [ ] Map `Status` to its string form in the projection, or register `JsonStringEnumConverter` — decide and record which
- [ ] An integration test asserting the generated SQL selects no column the response does not carry

## Edge cases

| Case | Behaviour |
|---|---|
| The identifier names no order | `Orders.OrderNotFound`. Nothing is written |
| The order has unfinished follow-up work | Returned normally, with `followUpPending: true`. It is readable, confirmable and cancellable |
| The same query runs twice | Identical answer. Nothing is stamped, created or tracked |
| An order with a hundred lines | All returned. The feature does not page — listing and paging are roadmap step 8 |

## Definition of Done

- [ ] An integration test reads back a placed order and asserts all seven facts
- [ ] A test asserts an unknown identifier returns `Orders.OrderNotFound`
- [ ] A test asserts the query writes nothing and tracks nothing
- [ ] `status` arrives as a string on the wire
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
