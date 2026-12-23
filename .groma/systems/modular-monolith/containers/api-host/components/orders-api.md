---
type: C4 Component
title: Orders API
status: stable
groma:
  id: orders-api
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs
      symbol: OrdersController
  technology: ASP.NET Core MVC
  color: violet
  icon: api
description: Exposes orders over HTTP.
---

Endpoints under `/api/v1/orders` to place, read, confirm and cancel an order. The controller translates between the wire contract and the module's commands and queries, and holds no business rule. It is open to anonymous callers because the module is an example.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Api/Controllers/ApiController.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Api/Controllers/ApiController.cs) | Maps errors to HTTP | Base class |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs) | [shared/ModularMonolith.Contracts/Orders/Responses/OrderResponse.cs](../../../../../../shared/ModularMonolith.Contracts/Orders/Responses/OrderResponse.cs) | Exposes wire contract | JSON |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/PlaceOrderCommandHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/PlaceOrderCommandHandler.cs) | Places orders | MediatR |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/ConfirmOrder/ConfirmOrderCommandHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/ConfirmOrder/ConfirmOrderCommandHandler.cs) | Changes order status | MediatR |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/CancelOrder/CancelOrderCommandHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/CancelOrder/CancelOrderCommandHandler.cs) | Changes order status | MediatR |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Api/Controllers/V1/OrdersController.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Queries/GetOrder/GetOrderQueryHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Queries/GetOrder/GetOrderQueryHandler.cs) | Reads orders | MediatR |
