---
status: current
mode: greenfield-bootstrap
updated_at: "2026-11-27"
reflects_commit: "a8f4c65"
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
    ContainerDb(pg, "Application database", "PostgreSQL", "One schema per module, plus core")
    ContainerDb(redis, "Cache", "Redis", "Distributed cache and locks")
    ContainerDb(mongo, "Settings store", "MongoDB", "Configuration documents")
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

The skeleton, the generator and one generated module, `Orders`, exist. The row marked *planned* is
a roadmap step, not code: nothing under that path is written yet.

| Module | Path | Layers | Wired at | Responsibility |
|---|---|---|---|---|
| Host | `src/Host/ModularMonolith.Host` | api | `Program.cs` | HTTP host, module registration, `migrate` start mode |
| SharedKernel | `src/SharedKernel/ModularMonolith.SharedKernel.{Domain,Application,Infrastructure,Api,TestUtilities}` | domain / app / infra / api | `DependencyInjection.cs` per layer | Cross-cutting concerns every module builds on |
| Orders | `src/Modules/Orders` | domain / app / infra / api / contracts | `OrdersModule.cs` | Write-side example — order aggregate; it raises a domain event, which nothing dispatches yet |
| Inventory *(planned)* | `src/Modules/Inventory` | domain / app / infra / api / contracts | `InventoryModule.cs` | Read-side example — stock projected from Orders' integration events. Needs the broker and the outbox dispatcher, neither of which is built |
| Architecture tests | `tests/ModularMonolith.ArchitectureTests` | tests | — | Enforces the boundary rules below |

## Conventions (the rules a new feature must match)

The source exists now: the skeleton, the generator and one generated module, `Orders`. The paths
below are real. `reflects_commit` in the frontmatter still predates all of it — regenerating this
map is `survey`'s job, not a hand edit.

- **Module wiring / registration:** each module is a type implementing the instance `IModule`, normally deriving from `ModuleBase` and marked `[Module]`; the host discovers modules from its dependency manifest (project libraries named `*.Modules.*`), so declaring the dependency is the only edit and there is no per-module call — `src/SharedKernel/…Api/Modules/`, `src/Modules/<M>/…Api/<M>Module.cs`. Note: `reflects_commit` predates this contract; regenerating the map is `survey`'s job
- **Error handling:** handlers return `ErrorOr<T>`; no exceptions for expected failures. One base controller maps error type to status code, puts `code` in the `ProblemDetails` extensions, copies error metadata through, and folds validation errors into `ValidationProblemDetails` — `src/SharedKernel/…Api/Controllers/ApiController.cs`
- **IDs:** GUID version 7, generated in the application with `Guid.CreateVersion7()`, never database-generated — `src/SharedKernel/…Domain/Abstractions/`
- **Persistence / DB access:** one `DbContext` per module, registered scoped and **never pooled**, because a recycled context can carry state from one unit of work into the next. Repository plus unit of work over the context — `src/Modules/<M>/…Infrastructure/Persistence/`
- **Migrations:** EF Core, owned by the module, in the module's Infrastructure project. One schema per module plus a `core` schema; each context's migrations-history table sits in its own schema under EF Core's default name. A shared entity mapped by more than one context is excluded from all but the owning context's migrations with `ExcludeFromMigrations` — `src/Modules/<M>/…Infrastructure/Persistence/Migrations/`
- **Tests:** TUnit with TUnit.Assertions; unit tests beside the module, integration tests against real dependencies via Testcontainers, database state reset by Respawn — `src/Modules/<M>/tests/`
- **Inter-module communication:** never a direct table read. Either a module contract (a synchronous in-process call through `…Contracts`) or an integration event over the broker — `src/Modules/<M>/…Contracts/`. The broker half is not built yet; the outbox table exists in `core`, the messaging does not. Do not confuse a module's `…Contracts` with `shared/ModularMonolith.Contracts`, which is the public HTTP wire contract and the only packable project
- **Style:** StyleCop through `StyleCop.ruleset` at the repository root, with `TreatWarningsAsErrors`, so a violation fails the build. Extension methods are C# 14 extension blocks — `StyleCop.ruleset`, `Directory.Build.props`
- **Observability:** Serilog from the `Serilog` configuration section; traces and log export over OTLP behind `OTEL_EXPORTER_OTLP_ENDPOINT`, unset meaning console only — `src/SharedKernel/…Api/Observability/Telemetry.cs`
- **Boundary rules, enforced:** the suite runs three rules over every module present — every project under `src/Modules/` is a declared dependency of the host; a module's domain references neither the mediator nor the ORM; no module declares a project reference to another module's internals, though its `…Contracts` is open. Each fails against a deliberately broken fixture — `tests/ModularMonolith.ArchitectureTests/`
- **Boundary rules, convention only:** one schema per module, module-owned migrations, no cross-schema foreign keys, `ExcludeFromMigrations` for a shared entity, and a module's presentation layer using only its own folder in the shared wire contract. Nothing checks these yet; `AGENTS.md` says which is which

## Datastores

| Store | Engine | Accessed via | Notes |
|---|---|---|---|
| Application database | PostgreSQL | EF Core / Npgsql | One schema per module, plus `core` |
| Cache and locks | Redis | StackExchange.Redis | Distributed cache; distributed locks |
| Settings store | MongoDB | MongoDB driver | Configuration documents |
| File storage | Object storage | Blob client | Exported files; Azurite in tests |
| Message broker | RabbitMQ | MassTransit 8.x | Integration events between modules |

## Frontend / UI foundation

<!-- N/A: no frontend — this is a backend service skeleton -->

## Where things live / closest precedents

- A new module → `src/Modules/<Name>/` with the five projects and a `tests/` folder, generated with `.template/module/create-module.sh`, modelled on Orders.
- A new cross-cutting capability → the matching `SharedKernel` layer, exposed as an interface from `…Application` or `…Domain` and implemented in `…Infrastructure`.
- A new migration → the owning module's `Infrastructure/Persistence/Migrations`, added with `dotnet ef migrations add <Name> --project src/Modules/<M>/…Infrastructure --startup-project src/Host/ModularMonolith.Host --context <M>DbContext --output-dir Persistence/Migrations`. A generated module has **no** migration: the generator does not know the schema its author is about to design, so the author creates the first one with that same command. The module's README carries it.

## Constraints & known tech-debt

- **MassTransit 8.x loses support on 31 December 2026.** Pinned deliberately to stay free; v9 is commercial. The skeleton's messaging abstractions sit behind SharedKernel interfaces so the broker library can be replaced without touching module code. Owner-accepted → [ADR-0005](./adr/0005-pin-free-library-versions.md)
- **MediatR is pinned at 12.5.0**, the last free release, April 2025. No fixes will arrive. Same mitigation: the mediator is used through SharedKernel abstractions.
- **Migration behaviour, verified by prototype.** Two contexts sharing one database track their migrations independently, whether their history tables share a name or not, and concurrent application does not deadlock. Measured on EF Core 11 and the PostgreSQL provider 11; see [ADR-0004](./adr/0004-module-owned-migrations.md). Not measured: whether the migration lock serialises under long-running migrations.
- **The `dotnet test` invocation needs the `--solution` switch**, because the repository opts into Microsoft.Testing.Platform in `global.json`. The older `dotnet test <solution>` form fails.
- **Local infrastructure uses offset host ports** (55432, 55672, 56379, 57017, 50000) so the stack does not collide with another local stack on the default ports.
- **The Inventory stock projection is eventually consistent**, so it cannot by itself prevent overselling. Where that invariant is enforced is open decision D5 in [roadmap](./roadmap.md); the example must answer it explicitly rather than leave the impression that a projection is a constraint.
- **Migrations must be backward compatible.** The failure policy can leave the database part-migrated between a failure and its fix, so a migration that drops or renames a column breaks the version still running → [ADR-0006](./adr/0006-migration-failure-policy.md).
- **No cross-schema foreign keys** means referential integrity between modules is the application's responsibility.
- **Five external systems** means integration runs start five containers; expect a slow suite.

## Reconciliation with the authored architecture doc

No authored architecture document exists in this repository; this map is the current reference.
It was produced in greenfield mode, so it records decided intent rather than scanned code.
