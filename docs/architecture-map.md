---
status: current
mode: greenfield-bootstrap
updated_at: "2026-11-27"
reflects_commit: "06be942"
language: ".NET 11 / C#"
build_cmd: "dotnet build ModularMonolith.slnx"
test_cmd: "dotnet test --solution ModularMonolith.slnx"
lint_cmd: "dotnet format ModularMonolith.slnx --verify-no-changes"
migration_tool: "ef-core"
frontend: ""
---

# Architecture map — Modular-Monolith

> The **target foundation** (`mode: greenfield-bootstrap`) — what the scaffold stage is about to
> materialize, and the rule set every feature afterwards follows. The C4 and the module inventory
> describe the baseline we are building, not code that exists; the conventions catalog is binding
> from the first line written. There is no authored architecture document in this repository, so
> this map is the reference.

## Stack

- Language / runtime: **.NET 11 / C#**. Chosen knowing .NET 11 is a standard-term release sharing
  an end-of-support date with the current long-term release → [ADR-0001](./adr/0001-target-net-11.md)
- Web framework: **ASP.NET Core**, controllers (not minimal APIs)
- Persistence: **EF Core** over **PostgreSQL** (Npgsql), module-owned migrations
- Messaging: **MassTransit 8.x** over **RabbitMQ**, pinned below the commercial line
  → [ADR-0005](./adr/0005-pin-free-library-versions.md)
- Mediator: **MediatR 12.5.0**, pinned below the commercial line → [ADR-0005](./adr/0005-pin-free-library-versions.md)
- Results and errors: **ErrorOr**, mapped centrally to `ProblemDetails`
- Validation: **FluentValidation**, run as a mediator pipeline behaviour
- Cache and locks: **Redis**; settings store: **MongoDB**; file storage: **blob storage**
- Tests: **TUnit** with **TUnit.Assertions**, **NSubstitute**, **Testcontainers**, **Respawn**
- Build / test / lint: see the machine keys in the frontmatter
- Solution format: `.slnx`; central package management via `Directory.Packages.props`

## C4 — target baseline

```mermaid
C4Container
    title Target containers — ModularMonolith
    Person(client, "API client", "Calls the service over HTTP")
    Container(host, "API host", "ASP.NET Core on .NET 11", "Registers modules, routes requests, applies migrations in migrate mode")
    Container(sk, "SharedKernel", "C# library set", "CQRS, persistence, messaging, tenancy, cross-cutting concerns")
    Container(mod_a, "Orders", "C# library set", "Aggregate, commands, domain events, outbox")
    Container(mod_b, "Inventory", "C# library set", "Queries, stock projection, caching")
    Container(bus, "Message broker", "RabbitMQ", "Integration events between modules")
    ContainerDb(pg, "Tenant databases", "PostgreSQL", "One database per tenant, one schema per module")
    ContainerDb(redis, "Cache", "Redis", "Distributed cache and locks")
    ContainerDb(mongo, "Settings store", "MongoDB", "Per-tenant configuration")
    ContainerDb(blob, "Blob storage", "Object storage", "Exported files")
    Rel(client, host, "HTTP")
    Rel(host, mod_a, "Registers and routes to")
    Rel(host, mod_b, "Registers and routes to")
    Rel(mod_a, sk, "Uses")
    Rel(mod_b, sk, "Uses")
    Rel(sk, pg, "EF Core")
    Rel(sk, redis, "Distributed cache and locks")
    Rel(sk, mongo, "Settings documents")
    Rel(sk, blob, "Exported files")
    Rel(mod_a, bus, "Publishes integration events")
    Rel(bus, mod_b, "Delivers integration events")
```

## Module inventory

Target layout. Nothing below exists yet; the scaffold stage creates it.

| Module | Path | Layers | Wired at | Responsibility |
|---|---|---|---|---|
| Host | `src/Host/ModularMonolith.Host` | api | `Program.cs` | HTTP host, module registration, `migrate` start mode |
| SharedKernel | `src/SharedKernel/ModularMonolith.SharedKernel.{Domain,Application,Infrastructure,Api,TestUtilities}` | domain / app / infra / api | `DependencyInjection.cs` per layer | Cross-cutting concerns every module builds on |
| Orders | `src/Modules/Orders` | domain / app / infra / api / contracts | `OrdersModule.cs` | Write-side example — order aggregate, domain events, outbox |
| Inventory | `src/Modules/Inventory` | domain / app / infra / api / contracts | `InventoryModule.cs` | Read-side example — stock projected from Orders' integration events |
| Architecture tests | `tests/ModularMonolith.ArchitectureTests` | tests | — | Enforces the boundary rules below |

## Conventions (the rules a new feature must match)

No source exists yet, so these name the file that will carry each convention rather than citing a
line. The scaffold stage materializes them; from then on they are citable.

- **Module wiring / registration:** each module exposes one `Add<Module>Module(...)` extension; the host calls one per module — `src/Modules/<M>/…Api/<M>Module.cs`
- **Error handling:** handlers return `ErrorOr<T>`; no exceptions for expected failures. One base controller maps error type to status code, puts `code` in the `ProblemDetails` extensions, copies error metadata through, and folds validation errors into `ValidationProblemDetails` — `src/SharedKernel/…Api/Controllers/ApiController.cs`
- **IDs:** GUID version 7, generated in the application with `Guid.CreateVersion7()`, never database-generated — `src/SharedKernel/…Domain/Abstractions/`
- **Persistence / DB access:** one `DbContext` per module, created **per unit of work and discarded** — never pooled, because a recycled context can carry state across a tenant boundary. Each tenant has one connection pool, built and sized by the service rather than by the registry, and shared by all that tenant's module contexts → [ADR-0007](./adr/0007-per-tenant-data-source-not-context-pooling.md). Repository plus unit of work over the context — `src/Modules/<M>/…Infrastructure/Persistence/`
- **Migrations:** EF Core, owned by the module, in the module's Infrastructure project. One schema per module plus a `core` schema; each context's migrations-history table sits in its own schema under EF Core's default name. A shared entity mapped by more than one context is excluded from all but the owning context's migrations with `ExcludeFromMigrations` — `src/Modules/<M>/…Infrastructure/Migrations/`
- **Tests:** TUnit with TUnit.Assertions; unit tests beside the module, integration tests against real dependencies via Testcontainers, database state reset by Respawn — `src/Modules/<M>/tests/`
- **Inter-module communication:** never a direct table read. Either a module contract (a synchronous in-process call through `…Contracts`) or an integration event over the broker — `src/Modules/<M>/…Contracts/`
- **Boundary rules, enforced:** no cross-module table mapping, no cross-schema foreign keys, no project reference from one module's internals to another's — `tests/ModularMonolith.ArchitectureTests/`

## Datastores

| Store | Engine | Accessed via | Notes |
|---|---|---|---|
| Tenant databases | PostgreSQL | EF Core / Npgsql | One database per tenant; one schema per module plus `core` |
| Tenant registry | PostgreSQL | EF Core | Lists tenants and their connection strings. Lives in its own **admin** database, not in a tenant database — the service cannot enumerate tenants from inside the databases it is trying to enumerate. Migrated once, before any tenant. |
| Cache and locks | Redis | StackExchange.Redis | Distributed cache; distributed locks |
| Settings store | MongoDB | MongoDB driver | Per-tenant configuration documents |
| File storage | Object storage | Blob client | Exported files; Azurite in tests |
| Message broker | RabbitMQ | MassTransit 8.x | Integration events between modules |

## Frontend / UI foundation

<!-- N/A: no frontend — this is a backend service skeleton -->

## Where things live / closest precedents

- A new module → `src/Modules/<Name>/` with the five projects and a `tests/` folder, modelled on Orders for write-side work or Inventory for read-side work.
- A new cross-cutting capability → the matching `SharedKernel` layer, exposed as an interface from `…Application` or `…Domain` and implemented in `…Infrastructure`.
- A new migration → the owning module's `Infrastructure/Migrations`, added with `dotnet ef migrations add <Name> --project src/Modules/<M>/…Infrastructure --startup-project src/Host/ModularMonolith.Host --context <M>DbContext`.

## Constraints & known tech-debt

- **MassTransit 8.x loses support on 31 December 2026.** Pinned deliberately to stay free; v9 is commercial. The skeleton's messaging abstractions sit behind SharedKernel interfaces so the broker library can be replaced without touching module code. Owner-accepted → [ADR-0005](./adr/0005-pin-free-library-versions.md)
- **MediatR is pinned at 12.5.0**, the last free release, April 2025. No fixes will arrive. Same mitigation: the mediator is used through SharedKernel abstractions.
- **Migration behaviour, verified by prototype.** Two contexts sharing one database track their migrations independently, whether their history tables share a name or not, and concurrent application does not deadlock. Measured on EF Core 11 and the PostgreSQL provider 11; see [ADR-0004](./adr/0004-module-owned-migrations.md). Not measured: whether the migration lock serialises under long-running migrations.
- **The `dotnet test` invocation needs the `--solution` switch**, because the repository opts into Microsoft.Testing.Platform in `global.json`. The older `dotnet test <solution>` form fails.
- **Local infrastructure uses offset host ports** (55432, 55672, 56379, 57017, 50000) so the stack does not collide with another local stack on the default ports.
- **The Inventory stock projection is eventually consistent**, so it cannot by itself prevent overselling. Where that invariant is enforced is open decision D5 in [roadmap](./roadmap.md); the example must answer it explicitly rather than leave the impression that a projection is a constraint.
- **Migrations must be backward compatible.** The failure policy leaves the estate mixed between a partial failure and its fix, so a migration that drops or renames a column breaks the tenants that have not migrated → [ADR-0006](./adr/0006-migration-failure-policy.md).
- **No cross-schema foreign keys** means referential integrity between modules is the application's responsibility.
- **Five external systems** means integration runs start five containers; expect a slow suite.

## Reconciliation with the authored architecture doc

No authored architecture document exists in this repository; this map is the current reference.
It was produced in greenfield mode, so it records decided intent rather than scanned code.
