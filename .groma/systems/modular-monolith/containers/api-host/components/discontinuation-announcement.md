---
type: C4 Component
title: Discontinuation announcement
status: stable
groma:
  id: discontinuation-announcement
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/PublishProductDiscontinuedHandler.cs
      symbol: PublishProductDiscontinuedHandler
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Contracts/ProductDiscontinuedModuleEvent.cs
      symbol: ProductDiscontinuedModuleEvent
  color: orange
  icon: notification
description: Tells other modules that a product was discontinued.
---

Translates the Catalog's internal domain event into the public `ProductDiscontinuedModuleEvent` and publishes it after the change is stored. The module event is part of the Catalog's `Contracts` project and carries only the product identifier.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/PublishProductDiscontinuedHandler.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/PublishProductDiscontinuedHandler.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Messaging/InMemoryEventBus.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Messaging/InMemoryEventBus.cs) | Publishes module event | IEventBus |
