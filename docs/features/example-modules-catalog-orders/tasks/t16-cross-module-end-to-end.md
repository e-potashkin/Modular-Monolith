---
id: T16
title: "Prove both crossings and the migration pass end to end through the host"
layer: "tests"
deps: ["T9", "T13"]
blocks: []
acs: ["AC-13", "AC-13b", "AC-19", "AC-14"]
files_hint: ["tests/ModularMonolith.Host.Tests"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T16 — Prove both crossings and the migration pass end to end through the host

## Place in the sequence

- **Blocked by:** T9 — Discontinue a product and publish the module event from a domain-event handler · T13 — Cancel the open orders for a discontinued product in one save · **Blocks:** nothing · **Wave:** 7 — after the publisher (T9) and the reaction (T13) exist.
- **Lane:** own lane: `tests/ModularMonolith.Host.Tests/`. The host is the only project that may reference both modules.

## Why (user story)

> **As a** calling service
> **I want** open orders for a discontinued product to be cancelled without my asking
> **So that** an order that is open when the Orders module reacts does not stay open for something
> that can no longer be sold
>
> — `spec.md §4, US-07, verbatim` · full text: [spec.md](../spec.md)

This task proves the story over HTTP: discontinue a product, and the open orders follow without the calling service asking.

## Inlined context

> The Catalog owns products. Orders owns orders and depends on the Catalog through the Catalog's
> contracts only. Placing an order calls the Catalog's service contract to check each product and take
> its price snapshot. Discontinuing a product publishes a module event, and Orders reacts by
> cancelling its open orders that carry that product.
>
> — `spec.md §1, committed approach, abridged` · full text: [spec.md](../spec.md)

> **Hard rule:** Time for open orders to follow a discontinued product: ≤ 5 s — an integration test
> that discontinues a product and waits for the open order to be cancelled.
>
> — `spec.md §6, row «Time for open orders to follow a discontinued product», abridged` · full text: [spec.md](../spec.md)

> **Hard rule:** The reaction can finish before the calling service reads its response, so a test that
> expects a strict order is flaky. Tests poll for the cancelled order within the 5 s target and assert
> no order.
>
> — `sad.md §11, risk row 8, abridged` · full text: [sad.md](../sad.md)

> Run the migration pass on an empty database: prepare the platform tables in the platform schema;
> then the Catalog tables and the Catalog migration history, both in the Catalog schema; then the
> Orders tables and the Orders migration history, both in the Orders schema. Postcondition: three
> schemas, each with its own migration history. Reverting is not an operator step: a migration test
> checks it (QS-7).
>
> — `sad.md §6, «Run the migration pass», abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** Availability: 0 new external dependencies — the readiness probe's dependency count is
> unchanged by this feature.
>
> — `spec.md §6, row «Availability», abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes. The tests read three schemas: `core`, `catalog` and `orders`, each with its own `__EFMigrationsHistory`.

## API contract

- Drives `POST /api/v1/products`, `POST /api/v1/products/{id}/discontinue`, `POST /api/v1/orders`, `POST /api/v1/orders/{id}/confirm`, `GET /api/v1/orders/{id}` — all without credentials.
- Polls `GET /api/v1/orders/{id}` until `status` = `cancelled`, for at most 5 s.

— `contracts/openapi.yaml, paths, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-13 — cross-context, open orders follow a discontinued product

> **Given** four orders — two open orders carrying a product, a confirmed order carrying the same
> product, and an open order that does not carry it
> **When** the calling service discontinues that product
> **Then** within the time §6 sets, both of the first two orders are cancelled and each records the
> move, the other two are unchanged, and the Catalog did this without knowing that Orders exists: a
> domain-event handler in the Catalog turned the recorded fact into a module event and handed it to
> the event bus. An order placed while the product was being discontinued can miss the reaction and
> stay open, and an open order can be confirmed before the reaction reaches it; the owner accepted
> both (§1)
>
> — `spec.md §5, AC-13, verbatim` · full text: [spec.md](../spec.md)

### AC-13b — domain invariant, the Catalog's change does not wait for Orders

> **Given** a product carried by open orders
> **When** the calling service discontinues it and the Orders module's reaction fails or the
> process stops before the reaction runs
> **Then** the product is still discontinued, the calling service was told the discontinuation
> succeeded, every one of the open orders stays open, the failure is logged, and nothing repairs
> them later. The reaction cancels all the open orders that carry the product with one plain save,
> or none of them. The
> owner accepted both losses: the event bus delivers a module event after the publishing request
> has answered, so neither a reaction that fails nor a process that stops can reach the calling
> service
>
> — `spec.md §5, AC-13b, verbatim` · full text: [spec.md](../spec.md)

### AC-19 — both schemas travel with their modules

> **Given** an empty database
> **When** the operator runs the migration pass
> **Then** the platform's tables are prepared first, then the Catalog's and the Orders module's
> tables each in the module's own schema with its own migration history. Reverting is not the
> operator's step and this feature gives the operator no procedure for it: a skeleton maintainer
> checks that reverting a module's migrations removes that module's own tables, while the module's
> schema and its migration history may remain
>
> — `spec.md §5, AC-19, verbatim` · full text: [spec.md](../spec.md)

### AC-14 — authorization, none by decision

> **Given** a calling service that presents no credentials
> **When** it uses any capability of the Catalog or of Orders
> **Then** the system serves it exactly as it serves any other caller, because both example modules
> opt out of authentication by a recorded decision; and a module capability that does not opt out
> still refuses an unauthenticated caller, because the skeleton's closed default is unchanged
>
> — `spec.md §5, AC-14, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Add a host fixture that runs the real host with both modules against one Testcontainers database, migrated by the migration pass — `tests/ModularMonolith.Host.Tests/`
- [x] AC-13: add two products; place two orders with product A, one more with A and confirm it, one with product B only; discontinue A; poll until the first two are cancelled; assert the other two are unchanged
- [x] AC-13b: replace the Orders reaction with a handler that throws (test registration); discontinue; assert 204, the product is discontinued, every open order stays open after the wait, and one log entry with type names only
- [x] AC-08 end to end: place an order that names an unknown product and a discontinued one; assert the 409 body
- [x] AC-19: run the migration pass on an empty database; assert `core` is prepared first, then `catalog` and `orders`, each with its own history table
- [x] Assert the readiness probe's dependency count is unchanged, and that every call above succeeds without credentials

## Edge cases

| Case | Behaviour |
|---|---|
| The reaction finishes before the `204` is read | Allowed. The test polls and asserts no order between the answer and the reaction |
| The reaction fails | The calling service was already told 204; the orders stay open; nothing repairs them |
| A confirmed order that carries the product | Unchanged |
| The orders are not cancelled within 5 s | The test fails (spec §6) |
| A real endpoint without `[AllowAnonymous]` | Still refused; the host test for the closed default from T2 keeps passing |

## Definition of Done

- [x] the AC-13 test passes by polling within 5 s
- [x] the AC-13b test asserts 204, the stored product status, the open orders and the log entry
- [x] the migration-pass test asserts three schemas and three history tables, with `core` first
- [x] the readiness dependency count equals the count before this feature
- [x] no test asserts the order of the HTTP answer and the reaction
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
