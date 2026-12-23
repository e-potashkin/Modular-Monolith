---
type: C4 Component
title: Domain event dispatch
status: stable
groma:
  id: domain-event-dispatch
  parent: api-host
  code:
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.LogMessages.cs
      symbol: DomainEventDispatchInterceptorLogMessages
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs
      symbol: DomainEventDispatchInterceptor
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/DomainEventDispatchException.cs
      symbol: DomainEventDispatchException
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/DomainEventNotification.cs
  technology: EF Core save interceptor
  color: blue
  icon: broadcast
description: Delivers an aggregate's events to in-module handlers after a save.
---

Hooks into the save of every module database context. It collects the raised events before the save and calls their handlers one by one after it. While an explicit transaction is open it defers delivery to the first save outside one.

Delivery runs inside the request and stops at the first failing handler. The request then reports a failure although the change is stored, and nothing delivers the events again.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Domain/Abstractions/AggregateRoot.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Domain/Abstractions/AggregateRoot.cs) | Collects raised events | EF Core change tracker |
| [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/PublishProductDiscontinuedHandler.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/PublishProductDiscontinuedHandler.cs) | Delivers domain event | In-process handler |
