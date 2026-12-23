---
type: C4 Component
title: Discontinued product reaction
status: stable
groma:
  id: discontinuation-reaction
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Events/ProductDiscontinuedModuleEventHandler.cs
      symbol: ProductDiscontinuedModuleEventHandler
  color: violet
  icon: inbox
description: Cancels open orders that contain a discontinued product.
---

Handles the Catalog's module event outside the original request. It loads every placed order that has a line for the product and cancels them in one save. Confirmed orders are left alone. Running it twice is safe, because a cancelled order is no longer selected.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Events/ProductDiscontinuedModuleEventHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Events/ProductDiscontinuedModuleEventHandler.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Contracts/ProductDiscontinuedModuleEvent.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Contracts/ProductDiscontinuedModuleEvent.cs) | Subscribes to discontinuations | Module event contract |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Events/ProductDiscontinuedModuleEventHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Events/ProductDiscontinuedModuleEventHandler.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs) | Cancels open orders | Direct call |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Events/ProductDiscontinuedModuleEventHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Events/ProductDiscontinuedModuleEventHandler.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs) | Updates open orders | EF Core |
