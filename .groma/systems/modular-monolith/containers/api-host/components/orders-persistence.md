---
type: C4 Component
title: Orders persistence
status: stable
groma:
  id: orders-persistence
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/Migrations/20261222065540_InitialCreate.cs
      symbol: _20261222065540_InitialCreate
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/Migrations/OrdersDbContextModelSnapshot.cs
      symbol: OrdersDbContextModelSnapshot
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrderConfiguration.cs
      symbol: OrderConfiguration
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs
      symbol: OrdersDbContext
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContextFactory.cs
      symbol: OrdersDbContextFactory
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Common/IUnitOfWork.cs
      symbol: IUnitOfWork
  technology: EF Core
  color: violet
  icon: database
description: Maps orders and their lines to the module's own database schema.
---

The Orders database context, which also serves as its unit of work, with the order mapping and the module-owned migrations. Lines are stored as an owned collection, so they load and save only with their order. Saving through it triggers domain-event dispatch.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs) | [Orders schema](../../application-database/components/orders-schema.md "orders-schema") | Persists orders | Npgsql |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContextFactory.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContextFactory.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/ModuleDataAccess.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/ModuleDataAccess.cs) | Shares context options | Direct call |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs) | Triggers event dispatch | EF Core interceptor |
