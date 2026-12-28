---
type: C4 Component
title: Order aggregate
status: stable
groma:
  id: order-aggregate
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs
      symbol: Order
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/OrderStatus.cs
      symbol: OrderStatus
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Errors/OrderErrors.cs
      symbol: OrderErrors
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Errors/RefusedProduct.cs
      symbol: RefusedProduct
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Events/OrderCancelled.cs
      symbol: OrderCancelled
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Events/OrderConfirmed.cs
      symbol: OrderConfirmed
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Events/OrderPlaced.cs
      symbol: OrderPlaced
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/ValueObjects/OrderLine.cs
      symbol: OrderLine
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/ValueObjects/Quantity.cs
      symbol: Quantity
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Errors/RefusalReason.cs
      symbol: RefusalReason
  color: violet
  icon: order
description: Holds an order's lines, status and allowed moves.
---

An order starts as placed and can move once, to confirmed or to cancelled. It owns its lines, each with a product identifier, a quantity and the price at placement. The aggregate returns a refusal instead of throwing, and raises a domain event for each change; no handler in this repository consumes those events. It also owns the module's error catalog.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Domain/Abstractions/AggregateRoot.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Domain/Abstractions/AggregateRoot.cs) | Raises domain events | Base class |
