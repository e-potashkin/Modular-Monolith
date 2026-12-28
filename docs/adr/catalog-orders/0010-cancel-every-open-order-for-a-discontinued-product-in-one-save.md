---
status: Accepted
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
---

# 0010 — Cancel every open order for a discontinued product in one save

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Project owner. Decided on 2026-12-22 with the requirements; the design did not re-open it.

## Context

Orders reacts to the module event by cancelling its open orders that carry the product. Each cancelled order must record the move, which means each goes through the aggregate's transition method and raises its domain event; a set-based update statement that bypasses the aggregate cannot do that. The reaction must also cancel all of them with one plain save, or none.

## Decision drivers

- Every cancelled order records the move, and the reaction cancels all of them or none.
- Open orders follow within 5 s.
- Exemplarity: the reaction reads like any other handler.

## Considered options

1. **One save for all the orders** — load every open order that carries the product, call `Cancel` on each, save once.
2. **One save for each order** — load the orders, and cancel and save them one at a time. Rejected by the owner on 2026-12-22; listed because it is the alternative a reader will ask about.

## Decision outcome

**Chosen:** One save for all the orders. A reaction that fails leaves every order open, which is one state to reason about, and the reaction is a query, a loop and a save.

## Consequences

**Positive**
- All or none: no order is cancelled while another for the same product stays open because of a failure.
- Two database round trips for the reaction: one read, one write.

**Negative**
- Every open order for the product is loaded into memory at once, with no bound.
- An order placed or confirmed while the reaction runs can be missed or overwritten; the owner accepted both.

**Neutral**
- The reaction's own save dispatches the cancelled orders' domain events like any other save.
- The read filters on the order's state and on a product identifier inside the owned lines; this decision does not settle whether that needs an index.

## Links

- Related ADR: [ADR-0007](./0007-accept-racing-moves-without-a-concurrency-token.md), [ADR-0002](./0002-deliver-module-events-through-an-in-memory-channel-and-a-hosted-reader.md)
