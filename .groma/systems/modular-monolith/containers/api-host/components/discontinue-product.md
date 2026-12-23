---
type: C4 Component
title: Discontinue product
status: stable
groma:
  id: discontinue-product
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/DiscontinueProductCommand.cs
      symbol: DiscontinueProductCommand
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/DiscontinueProductCommandHandler.cs
      symbol: DiscontinueProductCommandHandler
  color: orange
  icon: tag
description: Withdraws a product from sale.
---

Loads the product and asks the aggregate to discontinue itself. An unknown or already discontinued product is refused with the aggregate's own reason. Telling other modules is a separate step that runs after the save.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/DiscontinueProductCommandHandler.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/DiscontinueProductCommandHandler.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Entities/Product.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Domain/Entities/Product.cs) | Discontinues product | Direct call |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/DiscontinueProductCommandHandler.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/DiscontinueProductCommandHandler.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/CatalogDbContext.cs) | Stores product | EF Core |
