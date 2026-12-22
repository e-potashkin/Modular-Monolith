---
id: T10
title: "Remove the caller reference, the follow-up mark and the concurrency token from Orders"
layer: "domain"
deps: ["T3"]
blocks: ["T11"]
acs: ["AC-16b", "AC-19"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Domain", "src/Modules/Orders/ModularMonolith.Modules.Orders.Application", "src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence", "src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1", "shared/ModularMonolith.Contracts/Orders", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.ApiTests"]
owner: "Eugene Potashkin"
estimate: "L"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T10 — Remove the caller reference, the follow-up mark and the concurrency token from Orders

## Place in the sequence

- **Blocked by:** T3 — Stop domain-event dispatch at the first failure and delete the follow-up machinery from the kernel · **Blocks:** T11 — Return the refusal reason from Order.Confirm and Order.Cancel · **Wave:** 2 — after T3 removes the kernel types the handlers used.
- **Lane:** Orders lane, serialized: T10, then T11, then T12, then T13. All four edit `Order.cs`, the handlers and the Orders test projects.

## Why (user story)

> **As a** skeleton maintainer
> **I want** the follow-up machinery removed and the event bus added
> **So that** the shared kernel, the generator's sample and the rule files describe one simple
> shape
>
> — `spec.md §4, US-09, verbatim` · full text: [spec.md](../spec.md)

This task removes from Orders the three things that made the example hard to read.

## Inlined context

> Chosen: Remove the caller reference — delete the property, its unique index, its validation and the
> recovery; the same order placed twice is two orders.
>
> — `adr/0006-accept-duplicate-placement-without-a-caller-reference.md, Decision outcome, abridged` · full text: [adr/0006-accept-duplicate-placement-without-a-caller-reference.md](../adr/0006-accept-duplicate-placement-without-a-caller-reference.md)

> Chosen: Remove the token — delete the `xmin` mapping, the catch in each handler, the conflict error
> and the race tests.
>
> — `adr/0007-accept-racing-moves-without-a-concurrency-token.md, Decision outcome, abridged` · full text: [adr/0007-accept-racing-moves-without-a-concurrency-token.md](../adr/0007-accept-racing-moves-without-a-concurrency-token.md)

> Chosen: Replace — delete the two Orders migrations and the snapshot, and create one initial
> migration for Orders and one for the Catalog.
>
> — `adr/0012-replace-the-orders-migrations-with-one-initial-migration-per-module.md, Decision outcome, abridged` · full text: [adr/0012-replace-the-orders-migrations-with-one-initial-migration-per-module.md](../adr/0012-replace-the-orders-migrations-with-one-initial-migration-per-module.md)

> **Hard rule:** Length of the placement handler — baseline: 197 lines. Target: ≤ 60 lines when this
> feature merges.
>
> — `spec.md §7, first measure, verbatim` · full text: [spec.md](../spec.md)

> **Hard rule:** Migration reversibility: 0 failures over 1 apply-and-revert cycle against a real
> server — each module's own migration test in its integration suite, applying and reverting the
> tracked migrations (the Orders one exists today and is rewritten; the Catalog one is built here).
>
> — `spec.md §6, row «Migration reversibility», abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Table | Column or object | Change |
|---|---|---|
| `orders.orders` | `Reference` and its unique index `IX_orders_Reference` | removed (ADR-0006) |
| `orders.orders` | `FollowUpPending` | removed (ADR-0005) |
| `orders.orders` | the `xmin` concurrency-token mapping | removed (ADR-0007) |
| `orders.orders` | `Id` `uuid` PK · `PlacedOn` `timestamp with time zone` NOT NULL · `Status` `integer` NOT NULL | kept |
| `orders.order_lines` | `OrderId`, `ProductId` (composite PK), `Quantity` | kept; `Price` and `IX_order_lines_ProductId` arrive in T12 |

— `data-model.md §Entities, orders.orders «Removed from today's table», abridged` · full text: [data-model.md](../data-model.md)

The two existing migrations and the snapshot are deleted, and one `InitialCreate` is generated in their place (ADR-0012). T12 regenerates that one migration when the price is added; the staged pair `docs/features/example-modules-catalog-orders/migrations/02_create_orders.*` is compared there.

## API contract

- `POST /api/v1/orders`: the request loses the caller reference; `PlaceOrderRequest` is {`lines`}. A repeat creates a second order.
- `GET /api/v1/orders/{id}`: `OrderResponse` loses the caller reference.
- `POST /api/v1/orders/{id}/confirm` and `/cancel`: the concurrency refusal is gone; `409` is `Orders.StateTransitionNotAllowed` only.

— `contracts/openapi.yaml, info.description and operationId placeOrder, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-16b — the follow-up machinery is gone everywhere

> **Given** the repository after this feature
> **When** a skeleton maintainer searches the modules, the shared kernel, the generator's sample
> and the rule files
> **Then** they find no follow-up report on the save, no dispatch result, no follow-up mark, no
> re-raise, no caller reference and no concurrency token, and the boundary rule that required a
> handler to take the dispatch result is removed together with its test. The rule files no longer
> contradict the modules: they describe a factory that checks nothing, a transition method whose
> reason the handler returns, a service contract or a module event between modules, and integration
> events for service-to-service messaging only. The same search covers the rule files literally:
> `AGENTS.md`, `system-design.md`, `security.md`, `testing.md`, `database.md` and `performance.md`
> no longer mention a concurrency token, a handler for its failure, a caller reference, or a rule
> that a retried command must be safe to repeat
>
> — `spec.md §5, AC-16b, verbatim` · full text: [spec.md](../spec.md)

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

## Checklist

- [x] Remove `Reference`, `ReferenceMaxLength`, `FollowUpPending`, `HasSameLines`, the re-raise method and the reference checks from the aggregate; remove their errors and `OrderChangedConcurrently` — `src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/`
- [x] Remove the check-before-execute read, the unique-violation recovery and the reference from the placement command, validator and handler; remove the `DbUpdateConcurrencyException` catch from the confirm and cancel handlers — `src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/`
- [x] Remove the reference from the read model — `src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Queries/GetOrder/`, `shared/ModularMonolith.Contracts/Orders/`, `src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs`
- [x] Remove the reference mapping, its unique index and the `xmin` token — `src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrderConfiguration.cs`
- [x] Delete the two migrations and the snapshot; run `dotnet ef migrations add InitialCreate --project src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure --startup-project src/Host/ModularMonolith.Host --context OrdersDbContext --output-dir Persistence/Migrations`
- [x] Delete `PlaceOrderRecoveryTests`, `RivalPlacement`, `ConcurrencyRaceKit`, `ConfirmCancelOrderConcurrencyTests` and `OrderRaceTests`; merge the two migration tests into one apply-and-revert test; repair the rest — `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.*`

## Edge cases

| Case | Behaviour |
|---|---|
| The same order placed twice | Two orders with two identifiers (ADR-0006) |
| Two moves race on one order | Both can be stored; no handler catches anything (ADR-0007) |
| The generated migration holds `xmin` or `Reference` | Wrong: the configuration still maps it |
| A database built from the old migrations | Drop and re-create it. No deployed database exists (ADR-0012) |
| Revert | Both Orders tables are dropped; the schema and its history table may remain |

## Definition of Done

- [x] `grep -rniE 'Reference|FollowUp|Reraise|xmin|DbUpdateConcurrency|ChangedConcurrently' src/Modules/Orders shared/ModularMonolith.Contracts/Orders` finds no retired use
- [x] `Persistence/Migrations` holds one migration and one snapshot, and neither maps `xmin`
- [x] the Orders migration test applies and reverts with 0 failures
- [x] a test proves placing the same order twice stores two orders
- [x] `dotnet test --solution ModularMonolith.slnx` passes
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
