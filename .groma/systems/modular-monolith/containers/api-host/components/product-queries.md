---
type: C4 Component
title: Product queries
status: stable
groma:
  id: product-queries
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/GetProduct/GetProductQuery.cs
      symbol: GetProductQuery
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/GetProduct/GetProductQueryHandler.cs
      symbol: GetProductQueryHandler
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/ListProducts/ListProductsQuery.cs
      symbol: ListProductsQuery
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/ListProducts/ListProductsQueryHandler.cs
      symbol: ListProductsQueryHandler
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/ListProducts/ListProductsQueryValidator.cs
      symbol: ListProductsQueryValidator
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/ListProducts/ProductPage.cs
      symbol: ProductPage
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Common/ProductDetails.cs
      symbol: ProductDetails
  color: orange
  icon: inventory
description: Reads one product or a page of products.
---

Serves the read side of the Products API without changing state. The list is ordered by name and then by identifier, and a validator limits a page to 100 products.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/GetProduct/GetProductQueryHandler.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/GetProduct/GetProductQueryHandler.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs) | Reads products | EF Core |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/ListProducts/ListProductsQueryHandler.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/ListProducts/ListProductsQueryHandler.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs) | Reads products | EF Core |
