---
type: C4 Component
title: Module system
status: stable
groma:
  id: module-system
  parent: api-host
  code:
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/IModule.cs
      symbol: IModule
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/ModuleAttribute.cs
      symbol: ModuleAttribute
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/ModuleBase.cs
      symbol: ModuleBase
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/ModuleDiscovery.cs
      symbol: ModuleDiscovery
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/ModuleRegistry.cs
  color: blue
  icon: blocks
description: Finds the modules the host references and registers each one.
---

Searches the host's dependency manifest for project libraries named `*.Modules.*`, creates every `IModule` in them and calls its registration method. Adding a project reference is therefore the only step that enables a module.

It refuses to start when two modules claim one name or schema, and refuses to serve when no module exists. `ModuleBase` supplies the defaults a module normally keeps.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/ModuleRegistry.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/ModuleRegistry.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/CatalogModule.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/CatalogModule.cs) | Registers the module | IModule |
| [src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/ModuleRegistry.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/ModuleRegistry.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Api/OrdersModule.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Api/OrdersModule.cs) | Registers the module | IModule |
