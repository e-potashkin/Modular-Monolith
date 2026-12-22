# Orders module

**This is a worked example, not a sample.** The Orders module takes orders for the products of the
[Catalog module](../Catalog/README.md). It shows an aggregate with a child collection, and both ways
one module reaches another.

```
src/Modules/Orders/
  ModularMonolith.Modules.Orders.Domain          the order, its lines, its events, the error catalog
  ModularMonolith.Modules.Orders.Application     commands, queries, handlers, validators
  ModularMonolith.Modules.Orders.Infrastructure  the DbContext, its configuration, migrations
  ModularMonolith.Modules.Orders.Api             the module class and the controllers
  ModularMonolith.Modules.Orders.Contracts       what other modules may use — nothing yet
  tests/                                         this module's tests
```

The folders inside each project are fixed. See [`.claude/rules/csharp.md`](../../../.claude/rules/csharp.md).

## Endpoints

| Method and path | What it does |
|---|---|
| `POST /api/v1/orders` | Places an order |
| `GET /api/v1/orders/{id}` | Reads one order |
| `POST /api/v1/orders/{id}/confirm` | Confirms an open order |
| `POST /api/v1/orders/{id}/cancel` | Cancels an open order |

The full contract is
[`openapi.yaml`](../../../docs/features/example-modules-catalog-orders/contracts/openapi.yaml).
The request and response types live in `shared/ModularMonolith.Contracts/Orders/`.

**Every endpoint is open to any caller, by a recorded decision.** The skeleton chooses no
authentication scheme, and an example nobody can call teaches nothing. Do not deploy this module
where a caller you do not trust can reach it: anyone who can reach it can read, confirm or cancel
any order. The skeleton's closed default is unchanged for every other controller. See
[`.claude/rules/security.md`](../../../.claude/rules/security.md).

## The conventions worked through here

| Convention | Where |
|---|---|
| A factory that builds a valid aggregate and checks nothing | `Order.Place` |
| A transition method whose refusal the handler returns | `Order.Confirm` and `Order.Cancel`, returned by their command handlers |
| An aggregate owning a child collection | `Order.Lines`, mapped with `OwnsMany` in `OrderConfiguration` |
| A service contract call | `IProductCatalog`, called by `PlaceOrderCommandHandler` |
| A module event reaching another module | `ProductDiscontinuedModuleEventHandler` in `Events/` |

The two crossings:

```
Orders asks, and waits:    PlaceOrderCommandHandler ─▶ IProductCatalog ─▶ one verdict per product
Orders hears, later:       ProductDiscontinuedModuleEvent ─▶ ProductDiscontinuedModuleEventHandler
                                                              └─▶ cancels every open order that
                                                                  carries the product, in one save
```

- Each order line keeps the price the Catalog gave when the order was placed. A stored order never
  asks for the price again.
- If one product is refused, the whole order is refused. The answer names every refused product with
  its own reason.
- Orders depends on the Catalog's `Contracts` project only. The Catalog knows nothing about Orders.

The order raises `OrderPlaced`, `OrderConfirmed` and `OrderCancelled`. This module registers no
handler for them, because none of its use cases needs one. The Catalog shows a domain event that
reaches a handler.

## What this example accepts, and a real service must not copy

1. **A request can report failure although its change is stored.** A domain-event handler runs after
   the commit. If one is added here and it fails, the caller gets a 500 and the order stays stored. A
   caller that sends the placement again stores a second order: nothing recognises the repeat.
2. **Two moves that race can both be stored.** A confirm and a cancel that arrive together can both
   succeed. The last write wins, and both events are raised.
3. **A module event can be lost.** The event bus is in memory. An event still waiting when the process
   stops is never delivered, and a reaction that fails is logged and not retried. The open orders for
   that product then stay open.
4. **An order can stay open for a discontinued product.** An order that is placed or confirmed while
   its product is being discontinued can miss the reaction. Confirming does not ask the Catalog again,
   and nothing sweeps afterwards.
5. **The reaction reads every open order for the product at once.** The number has no limit. A service
   with many open orders per product must work in batches.

A service where one of these costs money needs a stored outbox, a guard against racing moves, a key
that recognises a repeated placement, or all three.

## Migrations

This module owns its migrations. They live in its Infrastructure project, under
`Persistence/Migrations/`. Its migration history table lives in its own schema, `orders`.

Add one:

```bash
dotnet ef migrations add <Name> \
  --project src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure \
  --startup-project src/Host/ModularMonolith.Host \
  --context OrdersDbContext \
  --output-dir Persistence/Migrations
```

Apply every module's migrations:

```bash
dotnet run --project src/Host/ModularMonolith.Host -- migrate
```

Migrations must be backward compatible. See
[`docs/adr/0006-migration-failure-policy.md`](../../../docs/adr/0006-migration-failure-policy.md).

## Tests

Each test project in `tests/` runs on its own: `dotnet test --project <path to the test project>`.
The integration tests need Docker. Without a reachable daemon they skip themselves and say so. The
tests that need both modules live in the repository's shared `tests/ModularMonolith.Host.Tests`.
