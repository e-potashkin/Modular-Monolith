---
type: C4 Component
title: Migration pass
status: stable
groma:
  id: migration-pass
  parent: api-host
  code:
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/MigrationFailure.cs
      symbol: MigrationFailure
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/MigrationPassResult.cs
      symbol: MigrationPassResult
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/MigrationRunner.cs
      symbol: MigrationRunner
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/MigrationTarget.cs
      symbol: MigrationTarget
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/MigrationTargetExtensions.cs
      symbol: MigrationTargetExtensions
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/SystemicMigrationFailureException.cs
      symbol: SystemicMigrationFailureException
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Api/Hosting/MigrationStartMode.cs
      symbol: MigrationStartMode
  technology: EF Core migrations
  color: blue
  icon: migration
description: Applies every module's migrations in order and reports failures.
---

Runs the registered migration targets, one per module, by declared order and then by name. A failure of the first target counts as systemic and stops the pass. A later failure is recorded and the pass continues. Either way the process exits non-zero, so the database can be left part-migrated and migrations must stay backward compatible (ADR-0006).

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/MigrationRunner.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/MigrationRunner.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs) | Applies migrations | EF Core |
| [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/MigrationRunner.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Migrations/MigrationRunner.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/Persistence/OrdersDbContext.cs) | Applies migrations | EF Core |
