---
status: Accepted
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
---

# 0007 — Accept racing moves on one order instead of carrying a concurrency token

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Project owner. Decided on 2026-12-22 with the requirements; the design did not re-open it.

## Context

The earlier decision ([orders ADR-0003](../orders/0003-refuse-the-losing-transition-with-xmin.md)) mapped the `xmin` system column as a concurrency token, and each transition handler caught the concurrency failure and returned a conflict. The owner's review found the catch to be one of the two things that made the example hard to read. The production service this skeleton follows accepts the same race.

## Decision drivers

- Non-goal: safety when two moves race on one order.
- No handling of a concurrency failure in any handler.
- No rule file mentions a concurrency token.

## Considered options

1. **Remove the token** — delete the `xmin` mapping, the catch in each handler, the conflict error and the race tests.
2. **Keep the token, map the failure centrally** — keep the `xmin` mapping and let the host exception handler turn the concurrency exception into a conflict answer, so handlers hold no catch. Rejected by the owner on 2026-12-22; listed because it is the alternative a reader will ask about.

## Decision outcome

**Chosen:** Remove the token. Central mapping keeps the handlers clean, but it keeps a mapping line, an error contract and a race test kit that a module author must still understand, and it conflicts with the requirement that a search of the rule files finds no concurrency token.

## Consequences

**Positive**
- A transition handler is a load, a transition method call and a save.
- The race test kit and its helpers leave the Orders integration tests.

**Negative**
- A confirm and a cancel that race can both be stored; the last write wins and both domain events are raised.
- The reaction to a discontinued product can overwrite a confirmation that raced it, and the reverse.

**Neutral**
- This supersedes [orders ADR-0003](../orders/0003-refuse-the-losing-transition-with-xmin.md).
- The owner accepted both races; a service where they cost money must not copy this.

## Links

- Related ADR: [ADR-0010](./0010-cancel-every-open-order-for-a-discontinued-product-in-one-save.md)
