---
type: C4 Component
title: Orders module registration
status: stable
groma:
  id: orders-module-registration
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Api/OrdersModule.cs
      symbol: OrdersModule
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Api/DependencyInjection.cs
      symbol: DependencyInjection
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Application/DependencyInjection.cs
      symbol: DependencyInjection
    - scanner: csharp
      file: src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/DependencyInjection.cs
      symbol: DependencyInjection
  color: violet
  icon: plugin
description: Declares the Orders module and registers its services.
---

The module entry point that the host discovers. It binds the module's database context, repository, unit of work and migration target.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/DependencyInjection.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/DependencyInjection.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/ModuleDataAccess.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/ModuleDataAccess.cs) | Registers data access | Dependency injection |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/DependencyInjection.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/DependencyInjection.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/MigrationTargetExtensions.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/MigrationTargetExtensions.cs) | Registers migration target | Dependency injection |
| [src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/DependencyInjection.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/DependencyInjection.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs) | Binds unit of work | Dependency injection |
