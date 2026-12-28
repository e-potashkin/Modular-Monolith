---
status: Accepted
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
---

# 0011 — Copy the price onto the order line at placement

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Project owner. Decided on 2026-12-22 with the requirements; the design did not re-open it.

## Context

An order records what was bought and at what price. The price belongs to the Catalog, and Orders may not read the Catalog's tables. The price snapshot is the product's price copied onto an order line when the order is placed.

## Decision drivers

- Every line carries the product's price at that moment, and reading an order shows it.
- `AGENTS.md` rule 4: a module never reads another module's tables.
- Reading one order has a p95 target of 100 ms and makes no call to the Catalog.

## Considered options

1. **Snapshot on the line** — the order line stores the price returned by the service contract at placement.
2. **Read the price when the order is read** — the line stores only the product identifier; reading an order calls the Catalog's service contract for current prices. Rejected by the owner on 2026-12-22; listed because it is the alternative a reader will ask about.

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
- The price is a plain decimal amount with no currency.

## Links

- Related ADR: [ADR-0001](./0001-return-a-verdict-per-product-from-one-batch-service-contract-call.md)
