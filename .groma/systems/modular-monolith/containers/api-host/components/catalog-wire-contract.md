---
type: C4 Component
title: Catalog wire contract
status: stable
groma:
  id: catalog-wire-contract
  parent: api-host
  code:
    - scanner: csharp
      file: shared/ModularMonolith.Contracts/Catalog/Requests/AddProductRequest.cs
      symbol: AddProductRequest
    - scanner: csharp
      file: shared/ModularMonolith.Contracts/Catalog/Responses/AddProductResponse.cs
      symbol: AddProductResponse
    - scanner: csharp
      file: shared/ModularMonolith.Contracts/Catalog/Responses/ProductPageResponse.cs
      symbol: ProductPageResponse
    - scanner: csharp
      file: shared/ModularMonolith.Contracts/Catalog/Responses/ProductResponse.cs
      symbol: ProductResponse
  color: orange
  icon: contract
description: Defines the HTTP request and response shapes for products.
---

The public shapes that HTTP callers of the Catalog bind to. They ship in the `ModularMonolith.Contracts` package, the repository's only packable project. This is not the contract other modules use; that is product availability and the discontinuation event.
