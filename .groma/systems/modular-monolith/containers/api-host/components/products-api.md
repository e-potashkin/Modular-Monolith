---
type: C4 Component
title: Products API
status: stable
groma:
  id: products-api
  parent: api-host
  code:
    - scanner: csharp
      file: src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs
      symbol: ProductsController
  technology: ASP.NET Core MVC
  color: orange
  icon: api
description: Exposes products over HTTP.
---

Endpoints under `/api/v1/products` to add, discontinue, read and list products. The controller translates between the wire contract and the module's commands and queries, and holds no business rule. It is open to anonymous callers because the module is an example.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Api/Controllers/ApiController.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Api/Controllers/ApiController.cs) | Maps errors to HTTP | Base class |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs) | [shared/ModularMonolith.Contracts/Catalog/Responses/ProductResponse.cs](../../../../../../shared/ModularMonolith.Contracts/Catalog/Responses/ProductResponse.cs) | Exposes wire contract | JSON |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/AddProduct/AddProductCommandHandler.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/AddProduct/AddProductCommandHandler.cs) | Adds products | MediatR |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/DiscontinueProductCommandHandler.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/DiscontinueProductCommandHandler.cs) | Discontinues products | MediatR |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/GetProduct/GetProductQueryHandler.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/GetProduct/GetProductQueryHandler.cs) | Reads products | MediatR |
| [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Api/Controllers/V1/ProductsController.cs) | [src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/ListProducts/ListProductsQueryHandler.cs](../../../../../../src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Queries/ListProducts/ListProductsQueryHandler.cs) | Reads products | MediatR |
