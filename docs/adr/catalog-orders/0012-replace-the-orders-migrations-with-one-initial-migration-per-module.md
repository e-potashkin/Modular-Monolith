---
status: Accepted
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
---

# 0012 — Replace the Orders migrations with one initial migration per module

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Project owner. Decided on 2026-12-22 with the requirements; the design did not re-open it.

## Context

The Orders schema loses the caller reference, its unique index and the follow-up mark, and its lines gain a price. The repository's rule is that migrations are backward compatible: expand first, contract in a later release. No deployed database exists for this skeleton.

## Decision drivers

- Assumption: the existing migrations are replaced, not extended, because a history of deleted columns teaches nothing.
- The migration pass prepares both schemas, each with its own migration history.
- 0 failures over 1 apply-and-revert cycle for each module.

## Considered options

1. **Replace** — delete the two Orders migrations and the snapshot, and create one initial migration for Orders and one for the Catalog.
2. **Extend** — keep the history and add migrations that drop the removed columns and add the price. Rejected by the owner on 2026-12-22; listed because it is the alternative a reader will ask about.

## Decision outcome

**Chosen:** Replace. The example then shows a module's first migration as its author would write it, and the Catalog and Orders look the same.

## Consequences

**Positive**
- Each module's migration history is one readable file.
- The module's migration test applies and reverts what a new module would have.

**Negative**
- A local database created from the old migrations must be dropped and re-created; the migration pass does not repair it.
- The example does not show the expand-then-contract sequence its own rule asks for.

**Neutral**
- This is a stated exception to the backward-compatibility rule, valid only because nothing is deployed.

## Links

- Related ADR: [ADR-0006](./0006-accept-duplicate-placement-without-a-caller-reference.md), [ADR-0011](./0011-copy-the-price-onto-the-order-line-at-placement.md)
