---
type: Groma Group
title: Request handling
description: Carries an HTTP request to its handler and maps the outcome.
groma:
  id: api-host-request-handling
  color: blue
  icon: route
---

Cross-cutting behavior that every module endpoint shares, so a module writes only its controller, handlers and validators.

## Members

- [API controller base](../systems/modular-monolith/containers/api-host/components/api-controller-base.md "api-controller-base")
- [Request pipeline](../systems/modular-monolith/containers/api-host/components/request-pipeline.md "request-pipeline")
- [Feature flags](../systems/modular-monolith/containers/api-host/components/feature-flags.md "feature-flags")
- [Unhandled failure handler](../systems/modular-monolith/containers/api-host/components/unhandled-failure-handler.md "unhandled-failure-handler")
