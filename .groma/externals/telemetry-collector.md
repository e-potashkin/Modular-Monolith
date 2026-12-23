---
type: C4 System
title: Telemetry collector
description: Receives exported logs and traces.
status: stable
groma:
  id: telemetry-collector
  technology: OTLP
  color: red
  icon: gauge
---

Any OTLP endpoint that a deployment configures. The local stack uses an Aspire dashboard. Without an endpoint, the service logs to the console only.
