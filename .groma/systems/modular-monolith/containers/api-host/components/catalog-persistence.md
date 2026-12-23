---
type: C4 Component
title: Catalog persistence
status: stable
groma:
  id: catalog-persistence
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs
      symbol: CatalogDbContext
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContextFactory.cs
      symbol: CatalogDbContextFactory
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/Migrations/20261222062544_InitialCreate.cs
      symbol: _20261222062544_InitialCreate
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/Migrations/CatalogDbContextModelSnapshot.cs
      symbol: CatalogDbContextModelSnapshot
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/ProductConfiguration.cs
      symbol: ProductConfiguration
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Common/IUnitOfWork.cs
      symbol: IUnitOfWork
  technology: EF Core
  color: orange
  icon: database
description: Maps products to the Catalog's own database schema.
---

The Catalog's database context, which also serves as its unit of work, with the product mapping and the module-owned migrations. Saving through it triggers domain-event dispatch.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs) | [Catalog schema](../../application-database/components/catalog-schema.md "catalog-schema") | Persists products | Npgsql |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContextFactory.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContextFactory.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/ModuleDataAccess.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/ModuleDataAccess.cs) | Shares context options | Direct call |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs) | Triggers event dispatch | EF Core interceptor |
