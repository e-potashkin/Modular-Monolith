---
type: C4 Component
title: Catalog module registration
status: stable
groma:
  id: catalog-module-registration
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/CatalogModule.cs
      symbol: CatalogModule
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/DependencyInjection.cs
      symbol: DependencyInjection
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/DependencyInjection.cs
      symbol: DependencyInjection
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/DependencyInjection.cs
      symbol: DependencyInjection
  color: orange
  icon: plugin
description: Declares the Catalog module and registers its services.
---

The module entry point that the host discovers. It binds the module's service contract, database context, repository, unit of work and migration target.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/DependencyInjection.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/DependencyInjection.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/ModuleDataAccess.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/ModuleDataAccess.cs) | Registers data access | Dependency injection |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/DependencyInjection.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/DependencyInjection.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/MigrationTargetExtensions.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/MigrationTargetExtensions.cs) | Registers migration target | Dependency injection |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/DependencyInjection.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/DependencyInjection.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs) | Binds unit of work | Dependency injection |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/DependencyInjection.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/DependencyInjection.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Services/ProductAvailabilityService.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Services/ProductAvailabilityService.cs) | Binds service contract | Dependency injection |
