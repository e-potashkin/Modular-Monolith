---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
ticket: "none — roadmap step 10"
---

# 0010 — Cancel every open order for a discontinued product in one save

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Eugene Potashkin (owner). Decided in `spec.md` on 2026-12-22 and recorded here; the `design` walk did not re-open it.

## Context

Orders reacts to the module event by cancelling its open orders that carry the product. AC-13 requires each cancelled order to record the move, which means each goes through the aggregate's transition method and raises its domain event; a set-based update statement that bypasses the aggregate cannot do that. AC-13b requires the reaction to cancel all of them with one plain save, or none.

## Decision drivers

- AC-13 and AC-13b.
- `spec.md` §6: open orders follow within 5 s.
- Quality goal 1 (exemplarity): the reaction reads like any other handler.

## Considered options

1. **One save for all the orders** — load every open order that carries the product, call `Cancel` on each, save once.
2. **One save for each order** — load the orders, and cancel and save them one at a time. Rejected by the owner in `spec.md` on 2026-12-22; listed because it is the alternative a reader will ask about.

## Decision outcome

**Chosen:** One save for all the orders. A reaction that fails leaves every order open, which is one state to reason about, and the reaction is a query, a loop and a save.

## Consequences

**Positive**
- All or none: no order is cancelled while another for the same product stays open because of a failure.
- Two database round trips for the reaction: one read, one write.

**Negative**
- Every open order for the product is loaded into memory at once, with no bound.
- An order placed or confirmed while the reaction runs can be missed or overwritten; the owner accepted both (`spec.md` §1).

**Neutral**
- The reaction's own save dispatches the cancelled orders' domain events like any other save.
- The read filters on the order's state and on a product identifier inside the owned lines; `data-model` decides whether that needs an index.

## Links

- Spec: [[../spec.md]]
- SAD: [[../sad.md]] §4
- Related ADR: [[0007-accept-racing-moves-without-a-concurrency-token]], [[0002-deliver-module-events-through-an-in-memory-channel-and-a-hosted-reader]]
