---
status: Accepted
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
---

# 0006 — Accept duplicate placement instead of keying placement on a caller reference

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Project owner. Decided on 2026-12-22 with the requirements; the design did not re-open it.

## Context

The earlier decision ([orders ADR-0002](../orders/0002-key-retry-safety-on-a-unique-caller-reference.md)) made placement safe to retry with a unique caller reference: a read before the write, the unique index as the backstop, and a recovery path for the attempt that lost the race. That recovery is three quarters of the 197-line placement handler.

## Decision drivers

- Non-goal: retry-safe placement.
- Placement handler at most 60 lines.
- At most 2 round trips, which placement now spends on the Catalog read and the write.

## Considered options

1. **Remove the caller reference** — delete the property, its unique index, its validation and the recovery; the same order placed twice is two orders.
2. **Keep the unique reference without recovery** — keep the property and the index, and answer a repeated reference with a conflict error. Rejected by the owner on 2026-12-22; listed because it is the alternative a reader will ask about.

## Decision outcome

**Chosen:** Remove the caller reference. Keeping the index without the recovery still costs a property, a validator rule, an error and a catch of the unique violation, and it teaches half of a pattern. The rule that a retried command must be safe to repeat leaves the rule files with its worked example.

## Consequences

**Positive**
- Placement is: ask the Catalog, build the order, add it, save.
- The read that looked for an earlier attempt is gone, which frees a round trip for the Catalog call.

**Negative**
- A calling service that retries a timed-out placement creates a second order.
- The skeleton no longer shows a retry-safe command anywhere.

**Neutral**
- This supersedes [orders ADR-0002](../orders/0002-key-retry-safety-on-a-unique-caller-reference.md).
- A service that needs it adds a unique business key.

## Links

- Related ADR: [ADR-0012](./0012-replace-the-orders-migrations-with-one-initial-migration-per-module.md)
