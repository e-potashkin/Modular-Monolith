---
type: C4 Component
title: Confirm or cancel order
status: stable
groma:
  id: order-status-changes
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/ConfirmOrder/ConfirmOrderCommand.cs
      symbol: ConfirmOrderCommand
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/ConfirmOrder/ConfirmOrderCommandHandler.cs
      symbol: ConfirmOrderCommandHandler
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/CancelOrder/CancelOrderCommand.cs
      symbol: CancelOrderCommand
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/CancelOrder/CancelOrderCommandHandler.cs
      symbol: CancelOrderCommandHandler
  color: violet
  icon: workflow
description: Moves a placed order to confirmed or cancelled.
---

Two commands with the same steps: load the order, ask the aggregate to make the move, and save. An unknown order, or one that is no longer open, is refused with the aggregate's reason.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/ConfirmOrder/ConfirmOrderCommandHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/ConfirmOrder/ConfirmOrderCommandHandler.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs) | Changes status | Direct call |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/CancelOrder/CancelOrderCommandHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/CancelOrder/CancelOrderCommandHandler.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs) | Changes status | Direct call |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/ConfirmOrder/ConfirmOrderCommandHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/ConfirmOrder/ConfirmOrderCommandHandler.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs) | Stores order | EF Core |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/CancelOrder/CancelOrderCommandHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/CancelOrder/CancelOrderCommandHandler.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs) | Stores order | EF Core |
