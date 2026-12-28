---
type: C4 Component
title: Place order
status: stable
groma:
  id: place-order
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/PlaceOrderCommand.cs
      symbol: PlaceOrderCommand
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/PlaceOrderCommandHandler.cs
      symbol: PlaceOrderCommandHandler
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/PlaceOrderCommandValidator.cs
      symbol: PlaceOrderCommandValidator
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/PlaceOrderLine.cs
      symbol: PlaceOrderLine
  color: violet
  icon: cart
description: Creates an order at the Catalog's current prices.
---

Handles the command that places an order. The validator checks 1 to 100 lines, a quantity of 1 to 10,000 and no repeated product, so the caller reads every failure at once. The handler then asks the Catalog whether every product is available, and passes the lines and the refused products to the order. The order holds the same rules and refuses a wrong order itself.

If any product cannot be ordered, the whole order is refused with a reason for each such product. Otherwise the order copies the prices and is saved once. A repeated request creates a second order.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/PlaceOrderCommandHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/PlaceOrderCommandHandler.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs) | Creates order | Direct call |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/PlaceOrderCommandHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/PlaceOrderCommandHandler.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs) | Stores order | EF Core |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/PlaceOrderCommandHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/PlaceOrderCommandHandler.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Services/ProductAvailabilityService.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Services/ProductAvailabilityService.cs) | Checks product availability | IProductAvailabilityService |
