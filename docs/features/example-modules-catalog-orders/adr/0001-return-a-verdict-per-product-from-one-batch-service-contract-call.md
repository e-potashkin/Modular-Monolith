---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
ticket: "none — roadmap step 10"
---

# 0001 — Return a verdict per product from one batch service contract call

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Eugene Potashkin (owner). Chosen in the `design` walk on 2026-12-22.

## Context

Placing an order must learn, for every product on the order, whether it can be ordered and at what price. `spec.md` AC-08 says the Catalog decides what can be ordered, that Orders asks once about all the products together, and that the calling service hears every product that cannot be ordered with its own reason. The call is the first synchronous crossing of a module boundary in this repository, so its shape is what a module author copies.

## Decision drivers

- AC-08: the Catalog decides, and the two refusal reasons (not held, discontinued) stay distinct.
- `spec.md` §6: at most 2 database round trips per command; for placement, one read through the service contract and one write.
- Quality goal 2 (boundary integrity): Orders sees the Catalog's `Contracts` project and nothing else.
- Quality goal 1 (exemplarity): the placement handler stays at or under 60 lines.

## Considered options

1. **Verdict per product** — one method takes every product identifier and returns, for each, one of three answers: can be ordered with its price, not held, or discontinued.
2. **Product facts, Orders decides** — one method returns identifier, price and product status for each product the Catalog holds; Orders derives the reasons.

## Decision outcome

**Chosen:** Verdict per product. The rule keeps one owner, as AC-08 requires, and Orders never learns the Catalog's status values. The Catalog publishes the interface and the verdict type in `ModularMonolith.Modules.Catalog.Contracts`, implements it in its `Application` project as one untracked query over the requested identifiers, and registers it. Orders' `Application` project references the Catalog's `Contracts` project and takes the interface by constructor injection.

## Consequences

**Positive**
- The rule 'a discontinued product cannot be ordered' lives in the Catalog only.
- One query answers the whole order, which keeps placement at two round trips.
- Renaming a product status does not break Orders.

**Negative**
- A new reason for refusal changes the contract and both modules.
- The Catalog's contract carries the concept 'can be ordered', which exists for its consumer.

**Neutral**
- The call runs in the caller's dependency-injection scope on the Catalog's own `DbContext`. The two contexts share a database but no transaction, so the price is the price at the moment of the read.
- The contract promises one verdict for each identifier, a product the Catalog does not hold included, so the caller handles no absent answer.

## Links

- Spec: [[../spec.md]]
- SAD: [[../sad.md]] §4
- Related ADR: [[0011-copy-the-price-onto-the-order-line-at-placement]], [[0013-forbid-cycles-among-module-contract-dependencies]]
