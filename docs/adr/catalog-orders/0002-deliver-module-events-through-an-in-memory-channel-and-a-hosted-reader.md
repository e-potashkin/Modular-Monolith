---
status: Accepted
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
---

# 0002 — Deliver module events through an in-memory channel and a hosted reader

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Project owner. Chosen during design on 2026-12-22.

## Context

Discontinuing a product must reach Orders without the Catalog knowing that Orders exists. The behaviour of the event bus is fixed: it stores nothing, the publishing request does not wait for the reaction, a reaction that fails is logged and not retried, and an event not yet delivered when the process stops is lost. The mechanism is shared-kernel code that every later module uses, so replacing it later touches every publisher and every handler.

## Decision drivers

- No broker, no outbox and no guaranteed delivery.
- The Catalog's change does not wait for Orders, and a failed reaction cannot reach the calling service.
- Open orders follow a discontinued product within 5 s; 0 new external dependencies.
- Exemplarity: a module author reads the bus in one sitting.

## Considered options

1. **Channel plus hosted reader** — publishing writes to an in-memory channel; one hosted background service reads it, opens a new scope for each handler and calls the registered handlers.
2. **MassTransit in-memory transport** — publish through the pinned messaging library configured without a broker, with a consumer in Orders.
3. **Callback after the response** — publishing registers a callback that runs when the HTTP response has been sent.

## Decision outcome

**Chosen:** Channel plus hosted reader. It needs no library, it works for a publisher that is not an HTTP request. The implementation lives in the shared kernel's `Infrastructure` project: an unbounded channel with one reader, and a new scope for each handler of the event's type, so a handler that cannot be built or whose scope cannot end fails alone (clarified on 2026-12-22 after review). A handler that throws is logged with the event's type name and the handler's type name, without the event's content, and the reader continues with the next handler and the next event.

## Consequences

**Positive**
- About 100 lines of plain code, and no new dependency for the readiness probe.
- Each reaction gets its own scope, so Orders uses its own `DbContext` and its own save.
- One module's failing handler does not stop another module's handler for the same event.

**Negative**
- The reaction can finish before the calling service reads its response; the requirement 'after the request has answered' holds as 'the request does not wait', not as a strict order.
- One reader handles events one after another, so a slow reaction delays the events behind it.
- An event still in the channel when the process stops is lost, and nothing reports it.

**Neutral**
- A test waits for the reaction by polling, bounded by the 5 s target.
- Moving to a broker later replaces the implementation behind `IEventBus`; it also changes delivery from at-most-once to at-least-once, which handlers written for this bus do not expect.

## Links

- Related ADR: [ADR-0003](./0003-reuse-the-kernel-event-bus-for-module-events.md), [ADR-0009](./0009-publish-the-module-event-from-a-catalog-domain-event-handler.md)
