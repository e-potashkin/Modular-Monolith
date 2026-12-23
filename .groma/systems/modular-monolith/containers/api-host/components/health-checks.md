---
type: C4 Component
title: Health checks
status: stable
groma:
  id: health-checks
  parent: api-host
  code:
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/HealthChecks/InfrastructureHealthChecks.cs
      symbol: InfrastructureHealthChecks
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Api/HealthChecks/ApplicationStartedHealthCheck.cs
      symbol: ApplicationStartedHealthCheck
  technology: ASP.NET Core health checks
  color: blue
  icon: pulse
description: Reports whether the application and its dependencies are ready.
---

Registers the readiness probes behind `/health/ready`: application startup, PostgreSQL, Redis, MongoDB and blob storage. A dependency is probed only when its connection string is configured. The liveness endpoint `/health` runs no probe, so a failing dependency does not restart the process.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/HealthChecks/InfrastructureHealthChecks.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/HealthChecks/InfrastructureHealthChecks.cs) | [Redis](../../../../../externals/redis.md "redis") | Probes readiness | Redis protocol |
| [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/HealthChecks/InfrastructureHealthChecks.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/HealthChecks/InfrastructureHealthChecks.cs) | [MongoDB](../../../../../externals/mongodb.md "mongodb") | Probes readiness | MongoDB driver |
| [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/HealthChecks/InfrastructureHealthChecks.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/HealthChecks/InfrastructureHealthChecks.cs) | [Blob storage](../../../../../externals/blob-storage.md "blob-storage") | Probes readiness | Azure Blob SDK |
| [src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/HealthChecks/InfrastructureHealthChecks.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/HealthChecks/InfrastructureHealthChecks.cs) | [Database connection](../../application-database/components/database-connection.md "database-connection") | Probes readiness | Npgsql |
