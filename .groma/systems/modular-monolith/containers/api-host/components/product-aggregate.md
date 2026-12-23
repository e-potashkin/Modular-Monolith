---
type: C4 Component
title: Product aggregate
status: stable
groma:
  id: product-aggregate
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Entities/Product.cs
      symbol: Product
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Entities/ProductStatus.cs
      symbol: ProductStatus
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Errors/ProductErrors.cs
      symbol: ProductErrors
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Events/ProductAdded.cs
      symbol: ProductAdded
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Events/ProductDiscontinued.cs
      symbol: ProductDiscontinued
  color: orange
  icon: inventory
description: Holds a product's state and the rule for discontinuing it.
---

A product is active or discontinued, and only an active one can be discontinued. The aggregate returns a refusal instead of throwing, and raises a domain event for each change. It also owns the module's error catalog.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Entities/Product.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Entities/Product.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Domain/Abstractions/AggregateRoot.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Domain/Abstractions/AggregateRoot.cs) | Raises domain events | Base class |
