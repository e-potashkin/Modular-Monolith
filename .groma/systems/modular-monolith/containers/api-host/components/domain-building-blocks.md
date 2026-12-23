---
type: C4 Component
title: Domain building blocks
status: stable
groma:
  id: domain-building-blocks
  parent: api-host
  code:
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Domain/Abstractions/AggregateRoot.cs
      symbol: AggregateRoot
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Domain/Abstractions/DomainEvent.cs
      symbol: DomainEvent
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Domain/Abstractions/Entity.cs
      symbol: Entity
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Domain/Abstractions/IDomainEvent.cs
      symbol: IDomainEvent
  color: blue
  icon: crate
description: Defines the entity, aggregate and domain-event base types.
---

The base types of every module's domain. An entity receives a version 7 GUID in the application, never from the database. An aggregate root records the domain events it raises until a save delivers them. This layer references neither the mediator nor the ORM.
