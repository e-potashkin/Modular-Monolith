---
status: Accepted
reviewers: ["Tech Lead"]
updated_at: "2026-11-28"
feature_size: "L"
---

# 0005 — Carry the order's lines on OrderPlaced only

- **Status:** Accepted
- **Date:** 2026-11-28
- **Deciders:** Project owner, Tech Lead

## Context

The order raises three domain events: `OrderPlaced`, `OrderConfirmed` and `OrderCancelled`. Nothing
consumes them today — the Orders module deliberately registers no handler for its own events — but
later work is meant to turn them into integration events crossing a module boundary, and to build a
stock projection on top of those. Once an event crosses a module boundary its shape is a contract to
version, so guessing small is expensive later.

This was carried as an open question, owned by the Tech Lead,
with a stated default: carry the order's lines and quantities.

The generated sample's `OrderPlaced` carries an identifier and a timestamp and nothing else.

## Decision drivers

- `.claude/rules/system-design.md`: "Keep an event small — one fact — but carry enough context that
  the handler need not re-query."
- `AGENTS.md` rule 4: a module never reads another module's tables. A consumer in another module
  therefore *cannot* re-query for the lines, however much it would like to.
- Two later pieces of work depend on these shapes, one of them the stock projection.
- The integration-event work will version these shapes, so the number of large shapes to version matters.

## Considered options

1. **`OrderPlaced` carries the full line set; `OrderConfirmed` and `OrderCancelled` carry the
   identifier and the moment.** A consumer that saw the placement already holds the lines.
2. **Every event carries the full line set and the current state** — each event is self-contained,
   so a consumer needs no memory of earlier events.

The generated sample's shape — identifier and moment only, on every event — is the status quo
rather than a third option: `AGENTS.md` rule 4 forbids a consumer in another module from reading
this module's tables, so an identifier-only event gives that consumer nothing to act on. It is
recorded here as what this decision replaces, not as something a decider could have chosen.

## Decision outcome

**Chosen: option 1**, which is the stated default.

Option 2 is the genuinely attractive alternative, and its advantage is real: a self-contained event
lets a consumer join the stream late without losing correctness, which matters once delivery is
asynchronous. It was rejected on two grounds. It turns an event from one fact into a state snapshot,
which is what `system-design.md` warns against; and it means versioning three large shapes instead
of one, when the integration-event work has to version them for real. A cancelled order would also carry up to a hundred
lines for a consumer that needs only the identifier.

## Consequences

**Positive**
- A later projection can derive stock from `OrderPlaced` plus the two lifecycle facts, with no cross-module
  read.
- One large shape to version later rather than three.
- Each event stays one fact, which is what the repository's own rules ask for.

**Negative**
- A consumer must hold the lines it saw on `OrderPlaced` to act on a later `OrderConfirmed`. A
  consumer that subscribes mid-stream, or loses its state, has an `OrderConfirmed` it cannot
  interpret.
- That gap is the integration-event work's to close — with redelivery from the outbox, or with a replay — which means
  this decision hands that work a requirement as well as a contract.

**Neutral**
- Nothing consumes these events inside this feature, so the shape is evidenced only by the shared
  kernel's dispatcher tests. The first real consumer may find the shape wants adjusting, and it is
  cheaper to adjust before it is published across modules than after.

## Links

- Related ADR: [ADR-0001](./0001-dispatch-domain-events-from-a-savechanges-interceptor.md), [ADR-0004](./0004-map-order-lines-as-an-owned-collection.md)
