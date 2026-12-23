---
type: Groma Flow
title: Discontinue a product
description: Discontinuing a product cancels the open orders that contain it.
groma:
  id: discontinue-a-product
---

The Catalog stores the change and announces it before the request ends. Orders reacts later, outside that request, so an open order can stay placed for a short time after the caller gets an answer. The announcement is held in memory only: if the process stops first, or the reaction fails, those orders stay open and nothing retries.

## Steps

| From | To | Action |
| --- | --- | --- |
| [API client](../actors/api-client.md "api-client") | [Products API](../systems/modular-monolith/containers/api-host/components/products-api.md "products-api") | Request that a product be discontinued |
| [Products API](../systems/modular-monolith/containers/api-host/components/products-api.md "products-api") | [Discontinue product](../systems/modular-monolith/containers/api-host/components/discontinue-product.md "discontinue-product") | Send the command through the request pipeline |
| [Discontinue product](../systems/modular-monolith/containers/api-host/components/discontinue-product.md "discontinue-product") | [Product aggregate](../systems/modular-monolith/containers/api-host/components/product-aggregate.md "product-aggregate") | Mark the product discontinued and raise the domain event |
| [Discontinue product](../systems/modular-monolith/containers/api-host/components/discontinue-product.md "discontinue-product") | [Catalog persistence](../systems/modular-monolith/containers/api-host/components/catalog-persistence.md "catalog-persistence") | Save the change |
| [Catalog persistence](../systems/modular-monolith/containers/api-host/components/catalog-persistence.md "catalog-persistence") | [Catalog schema](../systems/modular-monolith/containers/application-database/components/catalog-schema.md "catalog-schema") | Update the product row |
| [Catalog persistence](../systems/modular-monolith/containers/api-host/components/catalog-persistence.md "catalog-persistence") | [Domain event dispatch](../systems/modular-monolith/containers/api-host/components/domain-event-dispatch.md "domain-event-dispatch") | Hand over the raised events once the save succeeds |
| [Domain event dispatch](../systems/modular-monolith/containers/api-host/components/domain-event-dispatch.md "domain-event-dispatch") | [Discontinuation announcement](../systems/modular-monolith/containers/api-host/components/discontinuation-announcement.md "discontinuation-announcement") | Call the in-module handler inside the request |
| [Discontinuation announcement](../systems/modular-monolith/containers/api-host/components/discontinuation-announcement.md "discontinuation-announcement") | [Module event bus](../systems/modular-monolith/containers/api-host/components/module-event-bus.md "module-event-bus") | Queue the public module event and return |
| [Module event bus](../systems/modular-monolith/containers/api-host/components/module-event-bus.md "module-event-bus") | [Discontinued product reaction](../systems/modular-monolith/containers/api-host/components/discontinuation-reaction.md "discontinuation-reaction") | Deliver the event in a new scope, outside the request |
| [Discontinued product reaction](../systems/modular-monolith/containers/api-host/components/discontinuation-reaction.md "discontinuation-reaction") | [Order aggregate](../systems/modular-monolith/containers/api-host/components/order-aggregate.md "order-aggregate") | Cancel each placed order that contains the product |
| [Discontinued product reaction](../systems/modular-monolith/containers/api-host/components/discontinuation-reaction.md "discontinuation-reaction") | [Orders persistence](../systems/modular-monolith/containers/api-host/components/orders-persistence.md "orders-persistence") | Save all cancelled orders at once |
| [Orders persistence](../systems/modular-monolith/containers/api-host/components/orders-persistence.md "orders-persistence") | [Orders schema](../systems/modular-monolith/containers/application-database/components/orders-schema.md "orders-schema") | Update the order rows |
