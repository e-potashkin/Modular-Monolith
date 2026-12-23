---
type: C4 Component
title: Host composition root
status: stable
groma:
  id: host-composition-root
  parent: api-host
  code:
    - scanner: csharp
      file: src/Host/ModularMonolith.Host/DependencyInjection.cs
      symbol: DependencyInjection
    - scanner: csharp
      file: src/Host/ModularMonolith.Host/Program.cs
      symbol: Program
  color: blue
  icon: server
description: Assembles the application and selects serve or migrate mode.
---

The program entry point. It configures telemetry, discovers the module assemblies and registers the shared services and the modules. It then runs the migration pass when `migrate` is passed, or builds the HTTP pipeline and serves.

Serving requires at least one module; the migration pass does not. The authentication and authorization middleware are in place, but no scheme is registered: a deployment adds its own.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Host/ModularMonolith.Host/Program.cs](../../../../../../src/Host/ModularMonolith.Host/Program.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Api/Observability/Telemetry.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Api/Observability/Telemetry.cs) | Configures telemetry | Direct call |
| [src/Host/ModularMonolith.Host/Program.cs](../../../../../../src/Host/ModularMonolith.Host/Program.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/ModuleDiscovery.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/ModuleDiscovery.cs) | Discovers modules | Direct call |
| [src/Host/ModularMonolith.Host/Program.cs](../../../../../../src/Host/ModularMonolith.Host/Program.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Api/Hosting/MigrationStartMode.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Api/Hosting/MigrationStartMode.cs) | Runs migration pass | Direct call |
| [src/Host/ModularMonolith.Host/DependencyInjection.cs](../../../../../../src/Host/ModularMonolith.Host/DependencyInjection.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/HealthChecks/InfrastructureHealthChecks.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/HealthChecks/InfrastructureHealthChecks.cs) | Registers readiness probes | Dependency injection |
| [src/Host/ModularMonolith.Host/DependencyInjection.cs](../../../../../../src/Host/ModularMonolith.Host/DependencyInjection.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Application/DependencyInjection.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Application/DependencyInjection.cs) | Registers request handling | Dependency injection |
| [src/Host/ModularMonolith.Host/DependencyInjection.cs](../../../../../../src/Host/ModularMonolith.Host/DependencyInjection.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/DependencyInjection.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/DependencyInjection.cs) | Registers event bus | Dependency injection |
| [src/Host/ModularMonolith.Host/DependencyInjection.cs](../../../../../../src/Host/ModularMonolith.Host/DependencyInjection.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Api/ErrorHandling/UnhandledExceptionHandlerExtensions.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Api/ErrorHandling/UnhandledExceptionHandlerExtensions.cs) | Registers failure handling | Dependency injection |
