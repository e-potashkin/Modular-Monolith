---
type: C4 Component
title: Request pipeline
status: stable
groma:
  id: request-pipeline
  parent: api-host
  code:
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/Messages.cs
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Behaviors/LoggingBehavior.LogMessages.cs
      symbol: LoggingBehaviorLogMessages
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Behaviors/LoggingBehavior.cs
      symbol: LoggingBehavior
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Behaviors/ValidationBehavior.cs
      symbol: ValidationBehavior
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/DependencyInjection.cs
      symbol: DependencyInjection
  technology: MediatR and FluentValidation
  color: blue
  icon: pipeline
description: Logs and validates each command or query before its handler runs.
---

Defines the command and query contracts that modules implement, and registers the module handlers, validators and module-event handlers. Every request passes logging, then the feature-flag gate, then validation, and then reaches its one handler. A refused request returns errors and never reaches the handler.

Logs carry the request name, the duration and the error codes, never a description, because a description can hold caller input.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/SharedKernel/ModularMonolith.SharedKernel.Application/DependencyInjection.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Application/DependencyInjection.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Application/Behaviors/FeatureFlagBehavior.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Application/Behaviors/FeatureFlagBehavior.cs) | Checks feature flags | MediatR behavior |
