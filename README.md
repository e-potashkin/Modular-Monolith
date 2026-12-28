<div align="center">

<img src="docs/img/logo.svg" alt="Modular Monolith logo: one block made of four modules" width="140" height="140">

# Modular Monolith

**One application, independent modules, boundaries that the build enforces. A new module takes one command.**

[![CI][ci-shield]][ci-url]

[![.NET][dotnet-shield]][dotnet-url] [![PostgreSQL][postgres-shield]][postgres-url] [![Docker][docker-shield]][docker-url] [![Platforms][platform-shield]](#prerequisites) [![License][license-shield]](LICENSE)

[**Quick start**](#getting-started) &nbsp;•&nbsp; [**Modules**](#modules) &nbsp;•&nbsp; [**How it works**](#how-it-works) &nbsp;•&nbsp; [**Deploy**](#deployment) &nbsp;•&nbsp; [**Docs**](#documentation) &nbsp;•&nbsp; [**Contribute**](#contributing)

</div>

## About

A .NET starter for a service built as a modular monolith. You keep one deployable application, and you still get the boundaries that make each part easy to change.

- **Modules own their data.** One PostgreSQL schema and one set of migrations for each module.
- **Boundaries are tested.** The build fails when a module reaches into another module's code.
- **A generator does the wiring.** One command writes a module, its tests and its place in the solution.
- **Two working examples.** `Catalog` and `Orders` show a command, a query, a domain event and both ways for modules to talk.

## Getting started

### Prerequisites

| You need | For |
|---|---|
| [.NET 11 SDK][dotnet-url] | building and running |
| [Docker][docker-url] | PostgreSQL, the other dependencies and the integration tests |
| Git Bash or WSL, on Windows only | the module generator |

### Run it

**Step 1.** Start the dependencies.

```sh
docker compose -f docker-compose.infrastructure.yml up -d --wait
```

**Step 2.** Create each module's database schema.

```sh
dotnet run --project src/Host/ModularMonolith.Host -- migrate
```

**Step 3.** Start the service.

```sh
dotnet run --project src/Host/ModularMonolith.Host
```

**Step 4.** Open <http://localhost:5189/swagger> and call an endpoint.

<details>
<summary><b>Run the service in a container instead</b></summary>

Do step 1, then:

```sh
docker compose up -d --wait --build
```

Swagger is at <http://localhost:58080/swagger>. Traces and logs are in the Aspire dashboard at <http://localhost:18888>.

</details>

> **Warning:** The example endpoints need **no authentication**, and Swagger is on, so that you can call them. Before real callers can reach your service, delete or close the examples and set `Swagger:Enabled` to `false`.

## Modules

Each module is five projects and its own tests.

| Module | What it shows | Endpoints |
|---|---|---|
| [`Catalog`](src/Modules/Catalog/README.md) | A module that offers something to others: a service contract and a module event | `POST` and `GET /api/v1/products`, `GET /api/v1/products/{id}`, `POST /api/v1/products/{id}/discontinue`, `DELETE /api/v1/products/{id}` |
| [`Orders`](src/Modules/Orders/README.md) | A module that uses another one: an aggregate with lines, and a reaction to an event | `POST /api/v1/orders`, `GET /api/v1/orders/{id}`, `POST /api/v1/orders/{id}/confirm`, `POST /api/v1/orders/{id}/cancel` |

### Create a module

```sh
./new-module Billing --entity Invoice
```

<details>
<summary><b>What the command does</b></summary>

1. Checks the name. It refuses a name that another module uses.
2. Writes the module, its tests and its solution filter.
3. Adds the projects to the solution, and the module to the host.
4. Reads both changes back. If one is missing, it undoes everything.

It writes **no migration**. Design the schema first. The new module's README gives the command that creates the migration.

`dotnet new mm-module` is not a substitute: it writes the projects and connects nothing.

</details>

## How it works

A module talks to another module in two ways only: it calls a **service contract** and waits, or it handles a **module event** later.

```mermaid
flowchart LR
    caller("HTTP caller") --> host("<b>Host</b><br/>one process")
    host --> catalog("<b>Catalog</b><br/>module")
    host --> orders("<b>Orders</b><br/>module")
    orders -->|"service contract"| catalog
    catalog -.->|"module event"| orders
    catalog --> catalogDb[("schema<br/>catalog")]
    orders --> ordersDb[("schema<br/>orders")]

    classDef host fill:#4A8AF426,stroke:#4A8AF4,stroke-width:2px
    classDef catalog fill:#E8863A26,stroke:#E8863A,stroke-width:2px
    classDef orders fill:#8957E526,stroke:#8957E5,stroke-width:2px
    class host host
    class catalog,catalogDb catalog
    class orders,ordersDb orders
    linkStyle default stroke:#8B949E,stroke-width:1.5px
```

### Context map

Each module is a bounded context: its words mean one thing inside it. In each row, the two sides have these roles:

- The **upstream** module is an *open host service*: it offers the same contracts to every module and does not know who uses them. Its `Contracts` project is the *published language*, made of plain values.
- The **downstream** module has an *anticorruption layer*: its handlers turn the answers into its own words before its domain sees them.

| Downstream | Upstream | How |
|---|---|---|
| Orders | Catalog | Asks `IProductAvailabilityService` when it places and confirms an order. Handles `ProductDiscontinuedModuleEvent` |

A test fails when a row is missing, or when the modules no longer depend on each other.

### The rules

1. A module owns its schema, and no schema is shared.
2. A module owns its migrations.
3. A module never reads another module's tables.
4. No foreign keys across schemas.

[AGENTS.md](AGENTS.md) lists every rule and what checks it.

<details>
<summary><b>What is left out, and why</b></summary>

| Left out | Why |
|---|---|
| Authentication and authorization | A decision of your service. The base controller is closed with `[Authorize]`; the examples opt out. |
| Multi-tenancy | A decision of your service. |
| A message broker and an outbox | Module events travel in memory and can be lost when the process stops. |
| Caching | Redis is only a health-checked dependency. |

</details>

### Architecture map

<a href="https://e-potashkin.github.io/Modular-Monolith/">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://e-potashkin.github.io/Modular-Monolith/cover-dark.png">
    <img src="https://e-potashkin.github.io/Modular-Monolith/cover-light.png" alt="Map of the host, its modules, their data and the external systems">
  </picture>
</a>

[Open the interactive map](https://e-potashkin.github.io/Modular-Monolith/) to see every part, its files and its connections. It is built from [`.groma/`](.groma) after each push to `main`. In a fork, set the repository variable `PAGES_ENABLED` to `true` and choose GitHub Actions as the Pages source.

## API

| Address | What it gives |
|---|---|
| `/swagger` | Swagger UI. On by default; set `Swagger:Enabled` to `false` to turn it off. |
| `/swagger/{module}/swagger.json` | The generated OpenAPI document of one module, for example `catalog` |
| `/swagger/v1/swagger.json` | The generated OpenAPI document of all modules |
| `/health` | The process is up |
| `/health/ready` | The dependencies answer |

## Deployment

**Optional, and off by default.** After every push to `main`, the repository can publish its image and deploy it to your own Linux server.

```mermaid
flowchart LR
    push("push to main") --> checks("CI checks")
    checks --> publish("publish the image<br/>ghcr.io")
    publish --> deploy("deploy job")
    deploy -->|"Tailscale + restricted SSH key"| server("<b>your server</b><br/>pull, migrate, start,<br/>readiness check")

    classDef ci fill:#2DA44E26,stroke:#2DA44E,stroke-width:2px
    classDef target fill:#D4A01726,stroke:#D4A017,stroke-width:2px
    class push,checks,publish,deploy ci
    class server target
    linkStyle default stroke:#8B949E,stroke-width:1.5px
```

Set the repository variable `DEPLOY_ENABLED` to `true`, then follow the [deployment guide](deploy/README.md).

## Documentation

| You want to | Read |
|---|---|
| Learn the working conventions | [AGENTS.md](AGENTS.md) |
| See the detailed rules | [.claude/rules/](.claude/rules/) |
| Deploy to your own server | [Deployment guide](deploy/README.md) |

## Repository layout

<details>
<summary><b>Show the folders</b></summary>

| Folder | Holds |
|---|---|
| [`src/Host`](src/Host) | The HTTP host, which also runs the migrations |
| [`src/SharedKernel`](src/SharedKernel) | What every module builds on |
| [`src/Modules`](src/Modules) | The modules, each with its tests |
| [`shared/ModularMonolith.Contracts`](shared/ModularMonolith.Contracts) | What HTTP callers bind to; the only package |
| [`tests`](tests) | Architecture tests and host tests |
| [`.template/module`](.template/module) | The module generator and its checks |
| [`deploy`](deploy) | The optional deployment |

</details>

<details>
<summary><b>Stack</b></summary>

.NET 11, ASP.NET Core, EF Core, PostgreSQL, MediatR, FluentValidation, ErrorOr, Serilog, OpenTelemetry, TUnit and Testcontainers. The local setup also starts Redis, MongoDB, blob storage and an Aspire dashboard.

MediatR is pinned to its last free version. A newer version needs a paid licence for commercial use.

</details>

## Contributing

Read [AGENTS.md](AGENTS.md) first. It holds the working rules for people and for coding agents.

1. Create a branch: `feature/short-title` or `bugfix/short-title`.
2. Make the change, with its tests.
3. Open a pull request to `main`. CI must pass.

<details>
<summary><b>Commands to run before a pull request</b></summary>

```sh
dotnet build ModularMonolith.slnx
dotnet test --solution ModularMonolith.slnx
dotnet format ModularMonolith.slnx --verify-no-changes
```

After a change to the generator or its template:

```sh
for s in .template/module/verify/verify*.sh; do bash "$s" || echo "FAILED: $s"; done
```

</details>

## License

[MIT](LICENSE)

<!-- Links and images -->
[ci-shield]: https://github.com/e-potashkin/Modular-Monolith/actions/workflows/ci.yml/badge.svg
[ci-url]: https://github.com/e-potashkin/Modular-Monolith/actions/workflows/ci.yml
[dotnet-shield]: https://img.shields.io/badge/.NET-11-512BD4?style=for-the-badge&logo=dotnet&logoColor=white
[dotnet-url]: https://dotnet.microsoft.com/download
[postgres-shield]: https://img.shields.io/badge/PostgreSQL-18-4169E1?style=for-the-badge&logo=postgresql&logoColor=white
[postgres-url]: https://www.postgresql.org/
[docker-shield]: https://img.shields.io/badge/Docker-required-2496ED?style=for-the-badge&logo=docker&logoColor=white
[docker-url]: https://docs.docker.com/get-docker/
[platform-shield]: https://img.shields.io/badge/macOS%20%7C%20Windows%20%7C%20Linux-444441?style=for-the-badge
[license-shield]: https://img.shields.io/badge/License-MIT-2DA44E?style=for-the-badge
