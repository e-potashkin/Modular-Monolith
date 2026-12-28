---
type: C4 Component
title: Product availability
status: stable
groma:
  id: product-availability
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Contracts/IProductAvailabilityService.cs
      symbol: IProductAvailabilityService
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Contracts/ProductAvailability.cs
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Services/ProductAvailabilityService.cs
      symbol: ProductAvailabilityService
  color: orange
  icon: store
description: Tells other modules which products can be ordered, and at what price.
---

The Catalog's synchronous service contract, `IProductAvailabilityService`, and its implementation. A caller passes a batch of product identifiers and receives one answer for each: available with its price, not held, or discontinued. Available means that the Catalog holds the product and still sells it; it says nothing about stock. Callers reference only the `Contracts` project and never see the implementation.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Services/ProductAvailabilityService.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Services/ProductAvailabilityService.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs) | Reads products | EF Core |
