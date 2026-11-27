# Modular Monolith — working conventions

One deployable application, several independent modules, strict boundaries between them.
The reasoning behind the irreversible choices lives in `docs/adr/`; this file is the rule set.

## Layout

```
src/Host/ModularMonolith.Host          HTTP host; also the migration runner (`-- migrate`)
src/SharedKernel/*.Domain              entities, domain events, abstractions — depends on nothing
src/SharedKernel/*.Application         CQRS contracts, pipeline behaviours, tenancy ports
src/SharedKernel/*.Infrastructure      persistence, tenancy, health checks, migration targets
src/SharedKernel/*.Api                 module discovery, base controller
src/SharedKernel/*.TestUtilities       shared fixtures
src/Modules/<Module>/                  one folder per module, five projects + tests/
tests/ModularMonolith.ArchitectureTests  the boundary rules, enforced
tests/ModularMonolith.Host.Tests       the skeleton smoke test
```

## The rules that matter

1. **A module owns its schema.** One PostgreSQL schema per module, plus `core` for platform tables.
2. **A module owns its migrations.** They live in the module's Infrastructure project, never in a
   central migrations project.
3. **Each context's migrations-history table lives in its own schema**, under EF Core's default
   name. Two contexts in one database track their migrations independently — this was measured,
   not assumed; see `docs/adr/0004-module-owned-migrations.md`.
4. **A module never reads another module's tables.** Cross-module data moves through a module
   contract or an integration event.
5. **No cross-schema foreign keys.** Referential integrity between modules is the application's job.
6. **A shared entity mapped by more than one context** is excluded from all but the owning
   context's migrations with `ExcludeFromMigrations`.
7. **The domain layer references no library that can be swapped.** It does not reference the
   mediator or the ORM. An architecture test enforces both.

**Which of these a test actually enforces.** Rule 7 only, by
`tests/ModularMonolith.ArchitectureTests/LayeringTests.cs`, together with the application layer not
reaching infrastructure or the API. Rules 1, 2, 4, 5 and 6 are conventions today: `src/Modules/` is
empty, so a scan has nothing to inspect and would pass vacuously. **The first module must bring
those tests with it** — a rule nothing checks is a rule that erodes. Rule 3 was measured once
against EF Core 11 and the PostgreSQL provider, as ADR-0004 records; it has no standing test
either.

## Conventions

- **Errors.** Handlers return `ErrorOr<T>`; no exceptions for expected failures. `ApiController`
  maps error type to status code, puts `code` in the `ProblemDetails` extensions and folds
  validation failures into `ValidationProblemDetails`. Do not map status codes in a module.
- **IDs.** GUID version 7, from `Guid.CreateVersion7()`, generated in the application. Never
  database-generated.
- **Persistence.** One `DbContext` per module, registered **scoped**, never pooled — a recycled
  context can carry state from one unit of work into the next.
- **No tenancy here.** The skeleton has no tenant registry, no per-request tenant and no
  per-tenant connection. A service that needs multi-tenancy brings it as a package and chooses its
  own isolation model; the skeleton does not choose one for it. The full implementation lives on
  the branch `feature/tenant-aware-persistence` as the reference a package is built from. Why:
  `docs/adr/0011-tenancy-is-not-part-of-the-skeleton.md`.
- **No authentication scheme or authorization policy is chosen here**, and for the same reason: a
  scheme and a policy are decisions of the service. The host leaves the pipeline position where a
  deployment adds its own. The shared `ApiController` carries `[Authorize]`, so every module
  endpoint requires an authenticated caller; a module opts out of nothing.
- **Migrations must be backward compatible.** The migration pass stops if the FIRST target fails
  and continues past a later failure, exiting non-zero either way. So between a failure and its fix
  the database can be part-migrated, with one application version serving it. Expand first,
  contract in a later release: add a column, backfill, switch the reads, and only then drop the old
  one. See `docs/adr/0006-migration-failure-policy.md`.
- **Modules.** A module is a type implementing the instance interface `IModule`
  (`SharedKernel.Api/Modules/`). It normally derives from `ModuleBase`, which supplies the defaults,
  and carries the `[Module]` attribute that names it. The schema is derived as the name lower-cased.
  The migration order is the shared default, `ModuleBase.DefaultMigrationOrder`. The host discovers
  modules from its dependency manifest, over project libraries named `*.Modules.*`. To add a module,
  the host declares a dependency on it and nothing else is edited; a module the host does not
  reference is never found. A host that discovers no module refuses to serve. The migration pass
  (`-- migrate`) is exempt and still runs.
- **Test location.** A module keeps its tests inside its own folder, `src/Modules/<Module>/tests/`.
  The host's tests, the shared kernel's tests and the architecture tests stay in the repository's
  shared `tests/` folder.
- **Tests.** TUnit with `TUnit.Assertions` (`await Assert.That(x).IsEqualTo(y)`). Integration
  tests use Testcontainers; Respawn resets state between them.

## Commands

```bash
docker compose up -d --wait                                   # five dependencies, offset ports
dotnet build ModularMonolith.slnx                             # warnings are errors
dotnet test --solution ModularMonolith.slnx                   # Microsoft.Testing.Platform
dotnet format ModularMonolith.slnx --verify-no-changes        # what CI checks
dotnet run --project src/Host/ModularMonolith.Host -- migrate # every module, in order
```

Generating a module (writes the module, its tests, its solution-filter file and its entries in the
solution and the host; exits 2 on a bad name, 3 on a name that collides):

```bash
.template/module/create-module.sh <Name> [--entity <EntityName>]
```

The scripts beside it check the generator itself. Each builds in a scratch copy of the repository and
never writes the tracked tree: `verify.sh` (generate, build, test), `verify-template-engine.sh`,
`verify-wrapper.sh`, `verify-wrapper-rollback.sh`, `verify-migration.sh` and
`verify-solution-filter.sh`.

Adding a migration to a module:

```bash
dotnet ef migrations add <Name> \
  --project src/Modules/<Module>/ModularMonolith.Modules.<Module>.Infrastructure \
  --startup-project src/Host/ModularMonolith.Host \
  --context <Module>DbContext \
  --output-dir Persistence/Migrations
```

## Pinned dependencies — read before upgrading

`MediatR` and `MassTransit` are pinned with exact-version brackets in `Directory.Packages.props`
because later releases require a paid licence for commercial use. Raising either pin imposes that
obligation on every project generated from this skeleton. See
`docs/adr/0005-pin-free-library-versions.md`. MassTransit 8.x loses support on 2026-12-31; both
libraries are used only through SharedKernel abstractions so they can be replaced.

## This repository contains no employer or vendor information

No company names, product names, internal package prefixes, internal paths or internal table
names, in code, comments, commits or documents. Check before committing.
