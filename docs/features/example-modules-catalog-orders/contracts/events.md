---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
---

# Events — example-modules-catalog-orders

This document is the asynchronous contract for the one asynchronous flow in `sad.md` §6: "Open
orders follow a discontinued product — the reaction". It is derived from that flow, from critical
flow 2, and from ADR-0002, ADR-0003, ADR-0009 and ADR-0010.

> **This is a module event, not an integration event.** A module event stays inside one process.
> It is a plain record in the publishing module's `Contracts` project. No broker carries it, no
> table stores it, and no other service can read it. Integration events are for
> service-to-service messaging, and this feature does not build them (`spec.md` §3).
>
> So this document deviates from the pipeline's default event shape in four places. Each
> deviation follows an Accepted ADR, and each is marked **Deviation** below.

## Channel: the in-memory event bus

- **Producer:** the Catalog module. A domain-event handler beside the discontinue command handler
  publishes the event after the product's change is stored (ADR-0009).
- **Consumers:** the Orders module. One module-event handler in its `Application` project.
- **Carrier:** `IEventBus` in the shared kernel. Publishing writes to an unbounded in-memory
  channel. One hosted reader takes each event and calls every registered
  `IModuleEventHandler<T>` for the event's type, each handler in a new scope of its own (ADR-0002).
- **Delivery:** at most once. **Deviation** from at-least-once, by ADR-0002. An event still in the
  channel when the process stops is lost.
- **Ordering:** publication order inside one process, because one reader delivers one event after
  another. Replicas do not coordinate: each replica delivers only the events it published itself
  (`sad.md` §7).
- **Timing:** the publishing request does not wait for the reaction and cannot be failed by it
  (AC-13b). The order of the HTTP answer and the reaction is not guaranteed (`sad.md` §1,
  decision override).

## Event: product discontinued

**Name.** The event carries a plain name, *product discontinued* (`spec.md` §1). **Deviation**
from the `module.action.vN` convention, by ADR-0003: the event is a C# record, so its type is its
name and it has no version suffix. The `tasks` stage fixes the record's type name, because the
domain event and the module event share one plain meaning and must stay distinguishable
(`sad.md` §11).

**Payload.** One field. **Deviation** from the envelope with `event_id`, `event_type`, `version`
and `occurred_at`, by ADR-0003: a module event has no marker interface, no identifier and no
timestamp.

| Field | Type | Origin |
|---|---|---|
| `ProductId` | `Guid` (GUID version 7) | `data-model.md` → `catalog.products.Id` |

```json
{
  "ProductId": "0199a0d0-0000-7000-8000-000000000001"
}
```

The JSON above shows the shape only. The event is never serialised: the reader passes the record
to the handler in memory.

- **Required fields:** `ProductId`.
- **Origin:** `sad.md` §6, "Open orders follow a discontinued product — the reaction", message 1:
  "publish product discontinued with the product identifier".
- **Published when:** `POST /api/v1/products/{id}/discontinue` answers `204` (`openapi.yaml`,
  `discontinueProduct`). The event is not published when that request answers `404`, `409` or
  `500`.
- **Backwards-compatibility policy:** none is needed across deployments. The publisher and the
  consumer ship in one deployable, so the compiler checks every change to the record.

## What the consumer does

The Orders handler loads every open order that carries the product. It cancels each one through
the order's transition method. It stores all of them with one plain save, or none (ADR-0010,
AC-13b).

| Order when the reaction runs | Result |
|---|---|
| Open, and carries the product | Cancelled. The order records the move |
| Confirmed or cancelled, and carries the product | Unchanged. It is not loaded |
| Open, and does not carry the product | Unchanged. It is not loaded |

A calling service sees the result through `GET /api/v1/orders/{id}`: `status` becomes
`cancelled`. The target is 5 seconds after the discontinuation (`spec.md` §6).

## Idempotency and retry

- **Idempotency:** no event identifier exists, so the consumer cannot dedupe on one.
  **Deviation**, by ADR-0003. The handler is safe to repeat by its own logic: a second delivery
  finds no open order for the product and changes nothing (`sad.md` §2).
- **Retry:** none. A reaction that fails is logged with the event's type name and the handler's
  type name, and without the event's content (ADR-0002).
- **Dead-letter:** none. **Deviation**, by ADR-0002. After a failed reaction or a lost event,
  every open order for the product stays open and nothing repairs them later (AC-13b).
- **Publisher failure:** when the Catalog handler that publishes the event fails, the product
  stays discontinued, the HTTP request answers `500`, and the event is never published (AC-16).

A service where an order for a product that can no longer be sold costs money must not copy this
(`spec.md` §1).

## Schema registry

- **Registry:** none. The record lives in `ModularMonolith.Modules.Catalog.Contracts`, and that
  project is the only place another module may reference.
- **Validator:** the compiler, and the boundary suite in `tests/ModularMonolith.ArchitectureTests`
  (ADR-0013 forbids a cycle among module contract dependencies).
