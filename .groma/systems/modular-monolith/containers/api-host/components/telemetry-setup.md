---
type: C4 Component
title: Telemetry setup
status: stable
groma:
  id: telemetry-setup
  parent: api-host
  code:
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Api/Observability/Telemetry.cs
      symbol: Telemetry
  technology: Serilog and OpenTelemetry
  color: blue
  icon: trace
description: Configures structured logs, traces and their export.
---

Sets up logging from the `Serilog` configuration section, with the console as the fallback sink. When `OTEL_EXPORTER_OTLP_ENDPOINT` is set, it also exports logs and traces over OTLP. Traces cover HTTP requests and database calls, and leave out the health probes.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/SharedKernel/ModularMonolith.SharedKernel.Api/Observability/Telemetry.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Api/Observability/Telemetry.cs) | [Telemetry collector](../../../../../externals/telemetry-collector.md "telemetry-collector") | Exports telemetry | OTLP |
