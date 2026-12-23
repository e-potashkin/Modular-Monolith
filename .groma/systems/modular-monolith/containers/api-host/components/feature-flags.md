---
type: C4 Component
title: Feature flags
status: stable
groma:
  id: feature-flags
  parent: api-host
  code:
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Behaviors/FeatureFlagBehavior.LogMessages.cs
      symbol: FeatureFlagBehaviorLogMessages
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Behaviors/FeatureFlagBehavior.cs
      symbol: FeatureFlagBehavior
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Configuration/ConfigurationFeatureFlags.cs
      symbol: ConfigurationFeatureFlags
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Configuration/IFeatureFlags.cs
      symbol: IFeatureFlags
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/IFeatureGatedRequest.cs
      symbol: IFeatureGatedRequest
  color: blue
  icon: flag
description: Refuses a request whose feature is switched off.
---

A command or query opts in by declaring its own flag check. The gate runs before validation, so a request for a disabled feature does not reveal the shape of its input. Flags come from the `FeatureFlags` configuration section and are off by default. A deployment can register another source.

Neither the Catalog nor Orders uses a flag today.
