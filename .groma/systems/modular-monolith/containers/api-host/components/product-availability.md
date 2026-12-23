---
type: C4 Component
title: Product availability
status: stable
groma:
  id: product-availability
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Services/ProductCatalogReader.cs
      symbol: ProductCatalogReader
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Contracts/IProductCatalog.cs
      symbol: IProductCatalog
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Contracts/ProductVerdict.cs
  color: orange
  icon: check
description: Tells other modules which products can be ordered, and at what price.
---

The Catalog's synchronous service contract, `IProductCatalog`, and its implementation. A caller passes a batch of product identifiers and receives one verdict for each: can be ordered with its price, not held, or discontinued. Callers reference only the `Contracts` project and never see the implementation.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Services/ProductCatalogReader.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Services/ProductCatalogReader.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs) | Reads products | EF Core |
