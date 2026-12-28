---
type: Groma Flow
title: Place an order
description: An order is stored only when the Catalog accepts every product.
groma:
  id: place-an-order
---

The caller submits product identifiers and quantities. Orders asks the Catalog whether each product is available, copies the current prices and stores the order. If any product cannot be ordered, the request ends with a conflict that names each refused product, and nothing is stored.

## Steps

| From | To | Action |
| --- | --- | --- |
| [API client](../actors/api-client.md "api-client") | [Orders API](../systems/modular-monolith/containers/api-host/components/orders-api.md "orders-api") | Submit the products and quantities |
| [Orders API](../systems/modular-monolith/containers/api-host/components/orders-api.md "orders-api") | [Place order](../systems/modular-monolith/containers/api-host/components/place-order.md "place-order") | Send the command; the request pipeline logs and validates it before the handler runs |
| [Place order](../systems/modular-monolith/containers/api-host/components/place-order.md "place-order") | [Product availability](../systems/modular-monolith/containers/api-host/components/product-availability.md "product-availability") | Ask which products are available |
| [Product availability](../systems/modular-monolith/containers/api-host/components/product-availability.md "product-availability") | [Catalog persistence](../systems/modular-monolith/containers/api-host/components/catalog-persistence.md "catalog-persistence") | Read the price and status of the requested products |
| [Catalog persistence](../systems/modular-monolith/containers/api-host/components/catalog-persistence.md "catalog-persistence") | [Catalog schema](../systems/modular-monolith/containers/application-database/components/catalog-schema.md "catalog-schema") | Query the products table |
| [Place order](../systems/modular-monolith/containers/api-host/components/place-order.md "place-order") | [Order aggregate](../systems/modular-monolith/containers/api-host/components/order-aggregate.md "order-aggregate") | Create the order with the copied prices, if no product was refused |
| [Place order](../systems/modular-monolith/containers/api-host/components/place-order.md "place-order") | [Orders persistence](../systems/modular-monolith/containers/api-host/components/orders-persistence.md "orders-persistence") | Save the new order once |
| [Orders persistence](../systems/modular-monolith/containers/api-host/components/orders-persistence.md "orders-persistence") | [Orders schema](../systems/modular-monolith/containers/application-database/components/orders-schema.md "orders-schema") | Insert the order and its lines |
