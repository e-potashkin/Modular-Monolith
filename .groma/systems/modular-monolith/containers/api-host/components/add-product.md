---
type: C4 Component
title: Add product
status: stable
groma:
  id: add-product
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/AddProduct/AddProductCommand.cs
      symbol: AddProductCommand
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/AddProduct/AddProductCommandHandler.cs
      symbol: AddProductCommandHandler
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/AddProduct/AddProductCommandValidator.cs
      symbol: AddProductCommandValidator
  color: orange
  icon: tag
description: Creates an active product with a name and price.
---

Handles the command that adds a product. The validator bounds the name length and refuses a negative price, then the handler creates the aggregate and saves it once. Two products may share a name.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/AddProduct/AddProductCommandHandler.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/AddProduct/AddProductCommandHandler.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Entities/Product.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Entities/Product.cs) | Creates product | Direct call |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/AddProduct/AddProductCommandHandler.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/AddProduct/AddProductCommandHandler.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs) | Stores product | EF Core |
