---
type: C4 Component
title: Module event bus
status: stable
groma:
  id: module-event-bus
  parent: api-host
  code:
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Messaging/InMemoryEventBus.cs
      symbol: InMemoryEventBus
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Messaging/ModuleEventReader.LogMessages.cs
      symbol: ModuleEventReaderLogMessages
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Messaging/ModuleEventReader.cs
      symbol: ModuleEventReader
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/ModuleEventHandlerRegistration.cs
      symbol: ModuleEventHandlerRegistration
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/ModuleEvents.cs
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/DependencyInjection.cs
      symbol: DependencyInjection
  technology: .NET channel and hosted service
  color: blue
  icon: queue
description: Carries events between modules in memory, outside the request.
---

Publishers put a module event on an in-memory channel and do not wait for a reaction. A background reader takes the events one at a time and runs each registered handler in its own scope, so one handler cannot fail another or the publisher.

A failed reaction is logged and never retried. Events still waiting when the process stops are lost.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Messaging/ModuleEventReader.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Messaging/ModuleEventReader.cs) | [src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Events/ProductDiscontinuedModuleEventHandler.cs](../../../../../../src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Events/ProductDiscontinuedModuleEventHandler.cs) | Delivers module event | IModuleEventHandler |
