---
type: C4 Component
title: Module data access
status: stable
groma:
  id: module-data-access
  parent: api-host
  code:
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/ModuleDataAccess.cs
      symbol: ModuleDataAccess
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/Repository.cs
      symbol: Repository
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DesignTimeConnection.cs
      symbol: DesignTimeConnection
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Persistence/Persistence.cs
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Persistence/DatabaseErrors.cs
      symbol: DatabaseErrors
  technology: EF Core and Npgsql
  color: blue
  icon: database
description: Gives each module a database context, repository and unit of work.
---

Registers a module's scoped database context against the shared PostgreSQL connection, keeps its migrations-history table in the module's own schema and attaches domain-event dispatch. It also defines the repository and unit-of-work contracts and supplies the generic repository, so a module writes its own only when it needs an extra method.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/ModuleDataAccess.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/ModuleDataAccess.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs) | Attaches event dispatch | EF Core interceptor |
