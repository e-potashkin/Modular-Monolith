---
type: C4 Component
title: Order query
status: stable
groma:
  id: order-query
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Queries/GetOrder/GetOrderQuery.cs
      symbol: GetOrderQuery
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Queries/GetOrder/GetOrderQueryHandler.cs
      symbol: GetOrderQueryHandler
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Queries/GetOrder/OrderDetails.cs
      symbol: OrderDetails
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Queries/GetOrder/OrderLineDetails.cs
      symbol: OrderLineDetails
  color: violet
  icon: search
description: Reads one order with its lines.
---

Serves the read side of the Orders API without changing state. Prices are the ones copied when the order was placed, not the Catalog's current prices.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Queries/GetOrder/GetOrderQueryHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Queries/GetOrder/GetOrderQueryHandler.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs) | Reads orders | EF Core |
