---
type: C4 Component
title: Module template
status: stable
groma:
  id: module-template
  parent: module-generator
  code:
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Api/Controllers/V1/ModuleNameController.cs
      symbol: ModuleNameController
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Api/DependencyInjection.cs
      symbol: DependencyInjection
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Api/ModuleNameModule.cs
      symbol: ModuleNameModule
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Application/Commands/PlaceEntityName/PlaceEntityNameCommand.cs
      symbol: PlaceEntityNameCommand
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Application/Commands/PlaceEntityName/PlaceEntityNameCommandHandler.cs
      symbol: PlaceEntityNameCommandHandler
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Application/Commands/PlaceEntityName/PlaceEntityNameCommandValidator.cs
      symbol: PlaceEntityNameCommandValidator
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Application/Common/IUnitOfWork.cs
      symbol: IUnitOfWork
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Application/DependencyInjection.cs
      symbol: DependencyInjection
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Domain/Entities/EntityName.cs
      symbol: EntityName
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Domain/Errors/EntityNameErrors.cs
      symbol: EntityNameErrors
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Domain/Events/EntityNameClosed.cs
      symbol: EntityNameClosed
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Domain/Events/EntityNamePlaced.cs
      symbol: EntityNamePlaced
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Infrastructure/DependencyInjection.cs
      symbol: DependencyInjection
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Infrastructure/Persistence/EntityNameConfiguration.cs
      symbol: EntityNameConfiguration
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Infrastructure/Persistence/ModuleNameDbContext.cs
      symbol: ModuleNameDbContext
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Infrastructure/Persistence/ModuleNameDbContextFactory.cs
      symbol: ModuleNameDbContextFactory
    - scanner: csharp
      file: .template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Domain/ValueObjects/EntityNameName.cs
      symbol: EntityNameName
  technology: .NET project template
  color: pink
  icon: blueprint
description: Supplies the source of a new module with one sample use case.
---

The content that `dotnet new mm-module` copies, with the module and entity names substituted. It has the same layers as Catalog and Orders: a controller, a command with its handler and validator, an aggregate, a database context and the module registration.

The sample code is marked for deletion, and an architecture test fails until the author replaces it. The template carries no migration, because the author designs the schema first.
