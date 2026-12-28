# Catalog module

**This is a worked example, not a sample.** The Catalog owns the products that can be ordered, and
their prices. It shows how a module offers something to other modules. The
[Orders module](../Orders/README.md) shows how a module uses it.

```
src/Modules/Catalog/
  ModularMonolith.Modules.Catalog.Domain          the product, its events, the error catalog
  ModularMonolith.Modules.Catalog.Application     commands, queries, handlers, validators
  ModularMonolith.Modules.Catalog.Infrastructure  the DbContext, its configuration, migrations
  ModularMonolith.Modules.Catalog.Api             the module class and the controllers
  ModularMonolith.Modules.Catalog.Contracts       what other modules may use
  tests/                                          this module's tests
```

The folders inside each project are fixed. See [`.claude/rules/csharp.md`](../../../.claude/rules/csharp.md).

## Endpoints

| Method and path | What it does |
|---|---|
| `POST /api/v1/products` | Adds a product; a name that is taken answers `409` |
| `POST /api/v1/products/{id}/discontinue` | Discontinues a product, for good |
| `GET /api/v1/products/{id}` | Reads one product |
| `GET /api/v1/products` | Lists products, one page at a time |
| `DELETE /api/v1/products/{id}` | Deletes a product and frees its name |

The running service describes its requests and answers at `/swagger`.

**Every endpoint is open to any caller, by a deliberate decision.**
The skeleton chooses no authentication scheme, and an example nobody can call teaches nothing. Do
not deploy this module where a caller you do not trust can reach it: anyone who can reach it can
discontinue or delete every product. The skeleton's closed default is unchanged for every other controller.

## What other modules may use

`ModularMonolith.Modules.Catalog.Contracts` holds three types:

- `IProductAvailabilityService` — the **service contract**. It says which products are available: the
  Catalog holds them and still sells them. It says nothing about stock. Another module calls it and
  waits for the answer. One call covers every product the caller asks about.
- `ProductAvailability` — the answer for one product: `Available` with its price, `NotHeld`, or
  `Discontinued`.
- `ProductDiscontinuedModuleEvent` — the **module event**. The Catalog publishes it after it stores
  a product as discontinued. Another module handles it on its own time.

`shared/ModularMonolith.Contracts/Catalog/` is a different thing: the public wire contract that
HTTP callers bind to.

## The conventions worked through here

| Convention | Where |
|---|---|
| A factory that refuses a wrong aggregate, with every reason | `Product.Add`, returned by `AddProductCommandHandler` |
| A transition method whose refusal the handler returns | `Product.Discontinue`, returned by `DiscontinueProductCommandHandler` |
| A domain event reaching a handler | `PublishProductDiscontinuedHandler` |
| A service contract | `IProductAvailabilityService`, implemented by `ProductAvailabilityService` in `Services/` |
| A query validator for the shape of the input | `ListProductsQueryValidator` |

Discontinuing a product has one step outside its command handler:

```
DiscontinueProductCommandHandler      load ─▶ Product.Discontinue ─▶ save
                                                                      │ committed
PublishProductDiscontinuedHandler     ProductDiscontinued ◀───────────┘
                                          └─▶ IEventBus ─▶ ProductDiscontinuedModuleEvent ─▶ Orders
```

## What this example accepts, and a real service must not copy

1. **A request can report failure although its change is stored.** A domain-event handler runs after
   the commit. If it fails, the caller gets a 500 and the product stays discontinued. No other module
   is told. A caller that tries again is told that the product is already discontinued.
2. **Two moves that race can both be stored.** Two callers that discontinue one product at the same
   moment can both succeed, and the event is then published twice.
3. **A module event can be lost.** The event bus is in memory. An event still waiting when the process
   stops is never delivered.
4. **An order can stay open for a discontinued product.** An order that is placed while its
   product is being discontinued can miss the reaction. Nothing sweeps afterwards. Orders asks the
   Catalog again when it confirms, so such an order is refused then.

A service where one of these costs money needs a stored outbox, a guard against racing moves, or
both.

## Migrations

This module owns its migrations. They live in its Infrastructure project, under
`Persistence/Migrations/`. Its migration history table lives in its own schema, `catalog`.

Add one:

```bash
dotnet ef migrations add <Name> \
  --project src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure \
  --startup-project src/Host/ModularMonolith.Host \
  --context CatalogDbContext \
  --output-dir Persistence/Migrations
```

Apply every module's migrations:

```bash
dotnet run --project src/Host/ModularMonolith.Host -- migrate
```

Migrations must be backward compatible.

## Tests

Each test project in `tests/` runs on its own: `dotnet test --project <path to the test project>`.
The integration tests need Docker. Without a reachable daemon they skip themselves and say so. The
tests that need both modules live in the repository's shared `tests/ModularMonolith.Host.Tests`.
