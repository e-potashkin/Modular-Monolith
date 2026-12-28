# Catalog module

The Catalog is the bounded context that decides which products exist, what they cost and whether they
are still sold. It does not count stock, and it does not know who orders. The
[Orders module](../Orders/README.md) uses it.

**This is a worked example, not a sample.** Copy its shape into a module of your own.

## The language

These words mean the same in the code, the API and this file.

| Term | Meaning | In the code |
|---|---|---|
| Product | Something that can be ordered, with one name and one price | `Product`, the aggregate root |
| Product name | 1 to 200 characters, not blank. No two products share one, whatever the capitals | `ProductName`, a value object |
| Price | The amount for one unit, zero or more. It has no currency | `Price`, a value object |
| Active | The product is sold | `ProductStatus.Active` |
| Discontinued | The product is no longer sold. Final | `ProductStatus.Discontinued` |
| Available | What another module is told about an active product, with its price | `ProductAvailability` |

## The aggregate

`Product` is the only aggregate. Its name and its price never change, and it moves once.

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Active: Product.Add
    Active --> Discontinued: Product.Discontinue
    Discontinued --> [*]
```

| Rule | Held by |
|---|---|
| A name has 1 to 200 characters and no NUL character | `ProductName.Create` |
| A price is not negative | `Price.Create` |
| A product is added only with a right name and a right price | `Product.Add` |
| A discontinued product stays discontinued | `Product.Discontinue` |
| A deleted product is discontinued first, so the other modules hear of it | `Product.Delete` |
| A name belongs to one product | a unique index over the lower-cased name |

A product that exists is right, whichever path built it. `Product.Add` returns the product, or every
reason why it cannot exist. A refused move returns the reason, changes nothing and raises nothing. No
rule throws.

The aggregate cannot see the other products, so the database holds the last rule.
`AddProductCommandHandler` turns the refusal of the index into `ProductErrors.ProductNameTaken`.

`AddProductCommandValidator` builds the same value objects before the handler runs. It serves the
caller, who reads every failure at once. The product does not depend on it.

The aggregate raises one domain event for each change: `ProductAdded` and `ProductDiscontinued`. Only
the second one has a handler.

## The use cases

| Use case | Request | Steps |
|---|---|---|
| Add a product | `POST /api/v1/products` | `Product.Add`, save. A name that is taken answers `409` |
| Discontinue a product | `POST /api/v1/products/{id}/discontinue` | Load, `Product.Discontinue`, save, then tell the other modules |
| Delete a product | `DELETE /api/v1/products/{id}` | Load, `Product.Delete`, remove, save, then tell the other modules. The name is free again |
| Read a product | `GET /api/v1/products/{id}` | Read only the columns of the answer, without the aggregate |
| List products | `GET /api/v1/products` | Read one page, ordered by name |
| Say which products are available | none: another module asks | Read all the products of the question at once |

Telling the other modules is a step outside the command handler:

```mermaid
sequenceDiagram
    participant caller as HTTP caller
    participant command as DiscontinueProductCommandHandler
    participant publisher as PublishProductDiscontinuedHandler
    participant bus as IEventBus
    participant other as another module

    caller->>command: discontinue the product
    command->>command: load, Product.Discontinue
    command->>command: save and commit
    Note over command,publisher: The change is stored. A failure before the answer<br/>gives 500 and undoes nothing
    command->>publisher: ProductDiscontinued
    publisher->>bus: ProductDiscontinuedModuleEvent
    command-->>caller: 204
    Note over bus,other: Outside the request
    bus-)other: ProductDiscontinuedModuleEvent
```

The running service describes its requests and answers at `/swagger`.

**Every endpoint is open to any caller, by a recorded decision.** The skeleton chooses no
authentication scheme, and an example nobody can call teaches nothing. Do not deploy this module
where a caller you do not trust can reach it: anyone who can reach it can discontinue or delete every
product. The skeleton's closed default is unchanged for every other controller. See
[`.claude/rules/security.md`](../../../.claude/rules/security.md).

## The relation to the other modules

The Catalog is upstream. It offers two things in its `Contracts` project, and it does not know who
uses them. The [context map](../../../README.md#context-map) shows who does.

- `IProductAvailabilityService` is the **service contract**. Another module calls it and waits. One
  call covers every product the caller asks about. The answer for each product is a
  `ProductAvailability`: `Available` with its price, `NotHeld`, or `Discontinued`. It says nothing
  about stock.
- `ProductDiscontinuedModuleEvent` is the **module event**. The Catalog publishes it after it stores a
  product as discontinued. Another module handles it on its own time.

The contracts carry plain values, never a type of the domain. The types that HTTP callers use are a
different contract. They live in `shared/ModularMonolith.Contracts/Catalog/`.

## Where the code is

```
src/Modules/Catalog/
  ModularMonolith.Modules.Catalog.Domain          the aggregate, the value objects, the events, the errors
  ModularMonolith.Modules.Catalog.Application     one folder per use case, and the service in Services/
  ModularMonolith.Modules.Catalog.Infrastructure  the DbContext, the mapping, the migrations
  ModularMonolith.Modules.Catalog.Api             the module class and the controller
  ModularMonolith.Modules.Catalog.Contracts       what other modules may use
  tests/                                          this module's tests
```

The folders inside each project are fixed. See [`.claude/rules/csharp.md`](../../../.claude/rules/csharp.md).
The reasons behind the shape are in [`.claude/rules/system-design.md`](../../../.claude/rules/system-design.md).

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
