# Modular Monolith

A reusable .NET skeleton for building services as a modular monolith: one deployable
application, several independent modules, strict boundaries between them.

> **Status:** design stage. The specification is being written; no code yet.

## What this is

A starting point for a new service. It provides the cross-cutting plumbing — persistence,
messaging, caching, background jobs, auditing, multitenancy, testing — so a new project
begins with module boundaries already in place instead of adding them later.

## Shape

```
src/
  Host/                     the API host; also runs migrations as a start mode
  SharedKernel/
    *.Api                   module discovery, controllers, background tasks
    *.Application           CQRS abstractions, pipeline behaviours, caching, export
    *.Domain                entities, domain events, abstractions
    *.Infrastructure        persistence, repositories, messaging, options
    *.TestUtilities         shared test fixtures and fakes
  Modules/
    <Module>/
      *.Api                 controllers and module registration
      *.Application         commands, queries, handlers, validators
      *.Domain              aggregates, value objects, domain events
      *.Infrastructure      DbContext, migrations, repositories
      *.Contracts           what other modules may depend on
      tests/
tests/
  ArchitectureTests         the boundary rules, enforced
```

## Principles

1. A module owns its schema. One PostgreSQL schema per module, plus a `core` schema for
   platform tables.
2. A module owns its migrations. They live in the module, not in a central project, and each
   module keeps its own migrations-history table.
3. A module never reads another module's tables. Cross-module data moves through a contract
   or an integration event.
4. No cross-schema foreign keys. Referential integrity between modules is the application's job.
Architecture tests enforce the layering today — the domain depends on no other layer and on
neither the mediator nor the ORM, and the application depends on neither infrastructure nor the
API. **Rules 1 to 4 above are not yet enforced by a test**, because `src/Modules/` is empty and
there is nothing for such a test to inspect. The first module brings those tests with it; until
then the rules are conventions, not guarantees.

## What this deliberately leaves out

**Tenancy.** There is no tenant registry, no per-request tenant and no per-tenant connection. A
service that needs multi-tenancy brings it as a package and picks its own isolation model —
database per tenant, schema per tenant, or a discriminator — rather than inheriting one from a
template. A complete implementation of database-per-tenant, with an isolation test against real
databases, is preserved on the branch `feature/tenant-aware-persistence` as the reference a
package would be built from. Reasoning:
[ADR-0011](docs/adr/0011-tenancy-is-not-part-of-the-skeleton.md).

**Authentication and authorization.** No scheme, no policy, no `[Authorize]`. Those are decisions
of the service; the host leaves the pipeline position where a deployment adds its own.

## Stack

.NET 11, PostgreSQL, RabbitMQ, Redis, MongoDB and blob storage, with container-backed
integration tests.

## Documents

- [docs/idea-brief.md](docs/idea-brief.md) — the problem, the accepted decisions and the open questions.

## Licence

None. All rights reserved.
