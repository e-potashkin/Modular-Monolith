---
type: C4 Component
title: API controller base
status: stable
groma:
  id: api-controller-base
  parent: api-host
  code:
    - scanner: csharp
      file: src/SharedKernel/ModularMonolith.SharedKernel.Api/Controllers/ApiController.cs
      symbol: ApiController
  technology: ASP.NET Core MVC
  color: blue
  icon: api
description: Gives module endpoints request sending, error mapping and closed access.
---

The base class of every module controller. It provides the mediator sender and turns handler errors into problem responses: the error type selects the status code, and the error code and metadata travel in the body.

It carries `[Authorize]`, so an endpoint is closed unless it opts out. The Catalog and Orders examples opt out deliberately.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [src/SharedKernel/ModularMonolith.SharedKernel.Api/Controllers/ApiController.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Api/Controllers/ApiController.cs) | [src/SharedKernel/ModularMonolith.SharedKernel.Application/DependencyInjection.cs](../../../../../../src/SharedKernel/ModularMonolith.SharedKernel.Application/DependencyInjection.cs) | Sends requests | MediatR |
