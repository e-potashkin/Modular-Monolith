# Orders module

Orders is the bounded context that records what a customer orders, and whether the order goes ahead.
It does not decide which products exist, what they cost or whether they are still sold. The
[Catalog](../Catalog/README.md) decides that, and Orders asks.

**This is a worked example, not a sample.** Copy its shape into a module of your own.

## The language

These words mean the same in the code, the API and this file.

| Term | Meaning | In the code |
|---|---|---|
| Order | What a customer asked for, at the prices of that moment | `Order`, the aggregate root |
| Order line | One product of an order, with its quantity and its price | `OrderLine`, a value object that the order owns |
| Quantity | How many units of one product, from 1 to 10000 | `Quantity`, a value object |
| Placed | The order is recorded and waits for a decision. This is what **open** means | `OrderStatus.Placed` |
| Confirmed | The order goes ahead. Final | `OrderStatus.Confirmed` |
| Cancelled | The order does not go ahead. Final | `OrderStatus.Cancelled` |
| Refused product | A product that cannot be ordered, with the reason: the Catalog does not hold it, or has discontinued it | `RefusedProduct` and `RefusalReason` |

A product is not a term of this context. Orders keeps only its identifier and the price it had.

## The aggregate

`Order` is the only aggregate. It owns its lines: nothing loads, stores or changes a line without its
order. An order moves once.

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Placed: Order.Place
    Placed --> Confirmed: Order.Confirm
    Placed --> Cancelled: Order.Cancel
    Confirmed --> [*]
    Cancelled --> [*]
```

| Rule | Held by |
|---|---|
| Only an open order can be confirmed or cancelled | `Order.Confirm` and `Order.Cancel` |
| An order with a refused product cannot be placed or confirmed | `Order.Place` and `Order.Confirm` |
| An order has 1 to 100 lines, and names a product once | `Order.Place` |
| A quantity is from 1 to 10000 | `Quantity.Create` |
| A line has a price that is not negative | `OrderLine.Create` |
| A line keeps the price of the placement | `OrderLine`, which cannot change |

An order that exists is right, whichever path built it. `Order.Place` returns the order, or every reason
why it cannot exist. A refused move returns the reason, changes nothing and raises nothing. No rule
throws.

`PlaceOrderCommandValidator` checks the lines and the quantities too, before the Catalog is asked. It
serves the caller, who reads every failure at once. Its limits and messages are the domain's, and the
order does not depend on it.

The aggregate raises one domain event for each change: `OrderPlaced`, `OrderConfirmed` and
`OrderCancelled`. No use case needs them yet, so no handler exists. The Catalog shows a domain event
that reaches one.

## The use cases

| Use case | Request | Steps |
|---|---|---|
| Place an order | `POST /api/v1/orders` | Ask the Catalog, price the lines, `Order.Place`, save |
| Confirm an order | `POST /api/v1/orders/{id}/confirm` | Load, ask the Catalog again, `Order.Confirm`, save |
| Cancel an order | `POST /api/v1/orders/{id}/cancel` | Load, `Order.Cancel`, save |
| Read an order | `GET /api/v1/orders/{id}` | Read only the columns of the answer, without the aggregate |
| React to a discontinued product | none: a module event starts it | Load the open orders with the product, `Order.Cancel` each one, save once |

- Confirming asks again because a product can be discontinued after the placement. It does not change
  the price.
- When the Catalog refuses a product, the answer names every refused product with its reason. A
  confirm that is refused leaves the order open, and the caller can still cancel it.
- Cancelling never asks the Catalog.

The Catalog is asked twice, and the second answer can differ from the first:

```mermaid
sequenceDiagram
    participant caller as HTTP caller
    participant orders as Orders
    participant catalog as Catalog

    caller->>orders: place an order
    orders->>catalog: are the products available?
    catalog-->>orders: yes, with a price for each
    orders->>orders: Order.Place, save
    orders-->>caller: 201, the order is open

    Note over orders,catalog: A product is discontinued,<br/>and Orders has not heard of it yet

    caller->>orders: confirm the order
    orders->>catalog: are the products still available?
    alt every product is
        catalog-->>orders: yes
        orders->>orders: Order.Confirm, save
        orders-->>caller: 204, at the prices of the placement
    else a product is not
        catalog-->>orders: no, one is discontinued
        orders-->>caller: 409 with each refused product, the order stays open
    end
```

When Orders has already heard of it, the order is cancelled, and confirming it answers `409` too.

The running service describes its requests and answers at `/swagger`.

**Every endpoint is open to any caller, by a recorded decision.** The skeleton chooses no
authentication scheme, and an example nobody can call teaches nothing. Do not deploy this module
where a caller you do not trust can reach it: anyone who can reach it can read, confirm or cancel
any order. The skeleton's closed default is unchanged for every other controller. See
[`.claude/rules/security.md`](../../../.claude/rules/security.md).

## The relation to the Catalog

The Catalog is upstream and Orders is downstream. Orders uses the Catalog's `Contracts` project and
nothing else of it. The Catalog does not know that Orders exists. The
[context map](../../../README.md#context-map) shows every such relation.

```mermaid
flowchart BT
    subgraph catalog["<b>Catalog</b>: upstream, open host service, published language"]
        service("IProductAvailabilityService")
        event("ProductDiscontinuedModuleEvent")
    end
    subgraph orders["<b>Orders</b>: downstream, anticorruption layer"]
        commands("PlaceOrderCommandHandler<br/>ConfirmOrderCommandHandler")
        reaction("ProductDiscontinuedModuleEventHandler")
    end
    commands -->|"asks, and waits"| service
    reaction -.->|"handles later"| event

    classDef catalog fill:#E8863A26,stroke:#E8863A,stroke-width:2px
    classDef orders fill:#8957E526,stroke:#8957E5,stroke-width:2px
    class catalog,service,event catalog
    class orders,commands,reaction orders
    linkStyle default stroke:#8B949E,stroke-width:1.5px
```

Each arrow points at what Orders depends on. The handlers are the anticorruption layer. The domain of
Orders names no type of the Catalog. The command handlers turn a `ProductAvailability` into a
`RefusedProduct` or a price before the domain sees it. `Order.Place` and `Order.Confirm` receive the
refused products, and decide.

Orders offers nothing to other modules, so its own `Contracts` project is empty. The types its HTTP
callers use are a different contract. They live in `shared/ModularMonolith.Contracts/Orders/`.
`OrdersController` turns a status and a refusal reason into the words of that contract.

## Where the code is

```
src/Modules/Orders/
  ModularMonolith.Modules.Orders.Domain          the aggregate, the value objects, the events, the errors
  ModularMonolith.Modules.Orders.Application     one folder per use case, and the reaction in Events/
  ModularMonolith.Modules.Orders.Infrastructure  the DbContext, the mapping, the migrations
  ModularMonolith.Modules.Orders.Api             the module class and the controller
  ModularMonolith.Modules.Orders.Contracts       empty: no other module uses Orders
  tests/                                         this module's tests
```

The folders inside each project are fixed. See [`.claude/rules/csharp.md`](../../../.claude/rules/csharp.md).
The reasons behind the shape are in [`.claude/rules/system-design.md`](../../../.claude/rules/system-design.md).

## What this example accepts, and a real service must not copy

1. **A request can report failure although its change is stored.** A domain-event handler runs after
   the commit. If one is added here and it fails, the caller gets a 500 and the order stays stored. A
   caller that sends the placement again stores a second order: nothing recognises the repeat.
2. **Two moves that race can both be stored.** A confirm and a cancel that arrive together can both
   succeed. The last write wins, and both events are raised.
3. **A module event can be lost.** The event bus is in memory. An event still waiting when the process
   stops is never delivered, and a reaction that fails is logged and not retried. The open orders for
   that product then stay open. They cannot be confirmed, because confirming asks the Catalog again.
4. **An order can stay open for a discontinued product.** An order that is placed while its product is
   being discontinued can miss the reaction. Nothing sweeps afterwards. A confirm that gets the
   Catalog's answer just before the product is discontinued still succeeds.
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

Migrations must be backward compatible.

## Tests

Each test project in `tests/` runs on its own: `dotnet test --project <path to the test project>`.
The integration tests need Docker. Without a reachable daemon they skip themselves and say so. The
tests that need both modules live in the repository's shared `tests/ModularMonolith.Host.Tests`.
