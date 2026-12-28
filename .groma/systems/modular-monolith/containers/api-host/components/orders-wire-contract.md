---
type: C4 Component
title: Orders wire contract
status: stable
groma:
  id: orders-wire-contract
  parent: api-host
  code:
    - scanner: csharp
      file: shared/ModularMonolith.Contracts/Orders/Requests/OrderLineRequest.cs
      symbol: OrderLineRequest
    - scanner: csharp
      file: shared/ModularMonolith.Contracts/Orders/Requests/PlaceOrderRequest.cs
      symbol: PlaceOrderRequest
    - scanner: csharp
      file: shared/ModularMonolith.Contracts/Orders/Responses/OrderLineResponse.cs
      symbol: OrderLineResponse
    - scanner: csharp
      file: shared/ModularMonolith.Contracts/Orders/Responses/OrderResponse.cs
      symbol: OrderResponse
    - scanner: csharp
      file: shared/ModularMonolith.Contracts/Orders/Responses/PlaceOrderResponse.cs
      symbol: PlaceOrderResponse
    - scanner: csharp
      file: shared/ModularMonolith.Contracts/Orders/Responses/RefusedProductResponse.cs
      symbol: RefusedProductResponse
  color: violet
  icon: contract
description: Defines the HTTP request and response shapes for orders.
---

The public shapes that HTTP callers of Orders bind to. They ship in the `ModularMonolith.Contracts` package beside the Catalog's. The Orders module's own `Contracts` project is empty, because no module depends on Orders.
