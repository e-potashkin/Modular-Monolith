---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
ticket: "none — roadmap step 10"
---

# 0011 — Copy the price onto the order line at placement

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Eugene Potashkin (owner). Decided in `spec.md` on 2026-12-22 and recorded here; the `design` walk did not re-open it.

## Context

An order records what was bought and at what price (US-04). The price belongs to the Catalog, and Orders may not read the Catalog's tables. The glossary defines the price snapshot: the product's price copied onto an order line when the order is placed.

## Decision drivers

- AC-06 and AC-12: every line carries the product's price at that moment, and reading an order shows it.
- `AGENTS.md` rule 4: a module never reads another module's tables.
- `spec.md` §6: reading one order has a p95 target of 100 ms and makes no call to the Catalog.

## Considered options

1. **Snapshot on the line** — the order line stores the price returned by the service contract at placement.
2. **Read the price when the order is read** — the line stores only the product identifier; reading an order calls the Catalog's service contract for current prices. Rejected by the owner in `spec.md` on 2026-12-22; listed because it is the alternative a reader will ask about.

## Decision outcome

**Chosen:** Snapshot on the line. The order owns its copy, reading an order stays inside Orders, and the stored price is the price that was true at placement.

## Consequences

**Positive**
- Reading an order needs no call across the boundary.
- A later price change in a real service cannot rewrite history.

**Negative**
- The price is stored twice, once in each schema.
- The snapshot is taken from a read that shares no transaction with the write.

**Neutral**
- This feature offers no price change, so the copy and the original cannot differ here.
- The price is a plain decimal amount with no currency (`spec.md` §1).

## Links

- Spec: [[../spec.md]]
- SAD: [[../sad.md]] §4
- Related ADR: [[0001-return-a-verdict-per-product-from-one-batch-service-contract-call]]
