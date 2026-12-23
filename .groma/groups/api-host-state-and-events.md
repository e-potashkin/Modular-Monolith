---
type: Groma Group
title: State and events
description: Gives modules domain types, persistence and event delivery.
groma:
  id: api-host-state-and-events
  color: blue
  icon: layers
---

Two kinds of event meet here. Domain events stay inside one module and are delivered inside the request, after the save. Module events cross module boundaries and are delivered in memory, outside the request.

## Members

- [Domain building blocks](../systems/modular-monolith/containers/api-host/components/domain-building-blocks.md "domain-building-blocks")
- [Module data access](../systems/modular-monolith/containers/api-host/components/module-data-access.md "module-data-access")
- [Domain event dispatch](../systems/modular-monolith/containers/api-host/components/domain-event-dispatch.md "domain-event-dispatch")
- [Module event bus](../systems/modular-monolith/containers/api-host/components/module-event-bus.md "module-event-bus")
