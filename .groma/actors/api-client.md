---
type: C4 Actor
title: API client
description: Manages products and places orders over HTTP.
status: stable
groma:
  id: api-client
  color: blue
  icon: person
---

The caller of the public HTTP API. It binds to the wire contracts published in the `ModularMonolith.Contracts` package. The skeleton chooses no authentication scheme, so the example endpoints accept anonymous callers.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [API client](api-client.md "api-client") | [Products API](../systems/modular-monolith/containers/api-host/components/products-api.md "products-api") | Manages products | HTTP/JSON |
| [API client](api-client.md "api-client") | [Orders API](../systems/modular-monolith/containers/api-host/components/orders-api.md "orders-api") | Places orders | HTTP/JSON |
