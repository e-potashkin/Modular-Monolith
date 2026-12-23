---
type: Groma Group
title: Orders module
description: Places orders and moves them through their lifecycle.
groma:
  id: api-host-orders-module
  color: violet
  icon: cart
---

A worked example module. It depends on the Catalog: it asks which products can be ordered, and reacts when one is discontinued.

## Members

- [Orders API](../systems/modular-monolith/containers/api-host/components/orders-api.md "orders-api")
- [Orders wire contract](../systems/modular-monolith/containers/api-host/components/orders-wire-contract.md "orders-wire-contract")
- [Orders module registration](../systems/modular-monolith/containers/api-host/components/orders-module-registration.md "orders-module-registration")
- [Place order](../systems/modular-monolith/containers/api-host/components/place-order.md "place-order")
- [Confirm or cancel order](../systems/modular-monolith/containers/api-host/components/order-status-changes.md "order-status-changes")
- [Order query](../systems/modular-monolith/containers/api-host/components/order-query.md "order-query")
- [Discontinued product reaction](../systems/modular-monolith/containers/api-host/components/discontinuation-reaction.md "discontinuation-reaction")
- [Order aggregate](../systems/modular-monolith/containers/api-host/components/order-aggregate.md "order-aggregate")
- [Orders persistence](../systems/modular-monolith/containers/api-host/components/orders-persistence.md "orders-persistence")
