---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
ticket: "none — roadmap step 10"
---

# 0007 — Accept racing moves on one order instead of carrying a concurrency token

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Eugene Potashkin (owner). Decided in `spec.md` on 2026-12-22 and recorded here; the `design` walk did not re-open it.

## Context

`orders-write-side` ADR-0003 mapped the `xmin` system column as a concurrency token, and each transition handler caught the concurrency failure and returned a conflict. The owner's review found the catch to be one of the two things that made the example hard to read. The production service this skeleton follows accepts the same race.

## Decision drivers

- `spec.md` §3 non-goal: safety when two moves race on one order.
- AC-15: no handling of a concurrency failure in any handler.
- AC-16b: no rule file mentions a concurrency token.

## Considered options

1. **Remove the token** — delete the `xmin` mapping, the catch in each handler, the conflict error and the race tests.
2. **Keep the token, map the failure centrally** — keep the `xmin` mapping and let the host exception handler turn the concurrency exception into a conflict answer, so handlers hold no catch. Rejected by the owner in `spec.md` on 2026-12-22; listed because it is the alternative a reader will ask about.

## Decision outcome

**Chosen:** Remove the token. Central mapping keeps the handlers clean, but it keeps a mapping line, an error contract and a race test kit that a module author must still understand, and it conflicts with AC-16b's literal search.

## Consequences

**Positive**
- A transition handler is a load, a transition method call and a save.
- The race test kit and its helpers leave the Orders integration tests.

**Negative**
- A confirm and a cancel that race can both be stored; the last write wins and both domain events are raised.
- The reaction to a discontinued product can overwrite a confirmation that raced it, and the reverse.

**Neutral**
- This supersedes `orders-write-side` ADR-0003.
- The owner accepted both races in `spec.md` §1; a service where they cost money must not copy this.

## Links

- Spec: [[../spec.md]]
- SAD: [[../sad.md]] §4
- Related ADR: [[0010-cancel-every-open-order-for-a-discontinued-product-in-one-save]]
