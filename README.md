# Modular Monolith

A reusable .NET skeleton for building services as a modular monolith: one deployable
application, several independent modules, strict boundaries between them.

> **Status:** the skeleton boots, migrates and serves. Two example modules exist, `Catalog` and
> `Orders`. Orders calls the Catalog through a service contract and reacts to its module event.
> Service-to-service messaging is not part of the skeleton. The plan is in
> [docs/roadmap.md](docs/roadmap.md).

## What this is

A starting point for a new service. It provides the plumbing a module needs — persistence with
its own schema and migrations, the CQRS pipeline, health checks, structured logging and traces,
and a generator that creates a wired module in one command — so a new project begins with module
boundaries already in place instead of adding them later.

## Start here

```bash
docker compose -f docker-compose.infrastructure.yml up -d --wait   # the dependencies
dotnet run --project src/Host/ModularMonolith.Host -- migrate      # apply every module's schema
dotnet run --project src/Host/ModularMonolith.Host                 # serve
```

Create a module:

```bash
./new-module Billing
```

It writes the module, its tests and its solution filter, adds it to the
solution and makes the host depend on it, then verifies both changes and undoes everything if
either did not take. It writes no migration: the module's README gives the command that creates
the first one, once you have designed the schema.

`new-module` forwards to `.template/module/create-module.sh`, which is the same program under its
full name. `dotnet new mm-module` is **not** a substitute: the template writes the projects and
wires nothing, so a module created that way never migrates and never reaches the host.

It runs on Linux, macOS and Windows. On Windows use **Git Bash or WSL**: the wrapper is a shell
script, and it needs only a shell and the .NET SDK. The verification scripts beside it need a
POSIX environment, so run those under Linux, macOS or WSL.

## Deployment

A push to `main` that passes CI publishes the host image and deploys it to one home server, over
Tailscale and a restricted SSH key. A pull request deploys nothing. Setup, backup and restore are
in [deploy/README.md](deploy/README.md). This is a test environment, and the API it serves there
has no authentication.

A copy of this repository has no such server: remove the `publish` and `deploy` jobs from
`.github/workflows/ci.yml`, and the `deploy/` folder with its check, or point them at your own.

## Shape

```
src/
  Host/                     the HTTP host; also the migration runner (`-- migrate`)
  SharedKernel/
    *.Domain                entities, domain events, abstractions — depends on nothing
    *.Application           CQRS contracts, pipeline behaviours, feature flags
    *.Infrastructure        persistence, health checks, migration targets
    *.Api                   module discovery, base controller, telemetry, start modes
    *.TestUtilities         shared fixtures
  Modules/
    <Module>/
      *.Domain              aggregates, domain events
      *.Application         commands, queries, handlers, validators
      *.Infrastructure      DbContext, entity configurations, migrations, repositories
      *.Api                 controllers and the module's registration
      *.Contracts           what another module may reference
      tests/                the module's own tests
shared/
  ModularMonolith.Contracts the public wire contract, one folder per module; the only package
tests/
  ArchitectureTests         the boundary rules, enforced
  Host.Tests                the skeleton smoke test, both modules together, the latency figures
.template/module/           the generator: template, wrapper and its verify scripts
deploy/                     the home server: compose file, deploy and setup scripts, guide
solution-filters/           one filter per module, written by the generator
```

Note the two different contracts. A module's own `*.Contracts` is the **module-to-module**
boundary, which the boundary suite lets a sibling module reference. `shared/ModularMonolith.Contracts`
is the **public wire contract** its HTTP callers bind to.

## Principles

1. A module owns its schema. One PostgreSQL schema per module, and no shared one.
2. A module owns its migrations. They live in the module, not in a central project, and each
   context keeps its migrations-history table in its own schema.
3. A module never reads another module's tables. Cross-module data moves through a service
   contract or a module event.
4. No cross-schema foreign keys. Referential integrity between modules is the application's job.

**What a test actually enforces.** `ArchitectureTests` checks that every project under
`src/Modules/` is a declared dependency of the host, that a module's domain references neither the
mediator nor the ORM, and that no module reaches into another module's internals. Each rule also
has a test that fails against a deliberately broken fixture, so it is proven to bite rather than
passing vacuously. [AGENTS.md](AGENTS.md) lists every rule, what checks it, and which rules nothing
checks.

Continuous integration regenerates a throwaway module on every change and builds it, so a change
to the shared kernel that breaks the template fails the build that caused it.

## What this deliberately leaves out

**Tenancy.** There is no tenant registry, no per-request tenant and no per-tenant connection. A
service that needs multi-tenancy brings it as a package and picks its own isolation model —
database per tenant, schema per tenant, or a discriminator — rather than inheriting one from a
template. A complete implementation of database-per-tenant, with an isolation test against real
databases, is preserved on the branch `feature/tenant-aware-persistence` as the reference a
package would be built from. Reasoning:
[ADR-0011](docs/adr/0011-tenancy-is-not-part-of-the-skeleton.md).

**An authentication scheme and an authorization policy.** Those are decisions of the service; the
host leaves the pipeline position where a deployment adds its own. The shared `ApiController` does
carry `[Authorize]`, so an endpoint built on it is closed by default. Until a deployment supplies
a scheme, such an endpoint fails loudly — there is nothing to challenge with — which is
deliberate. Three recorded exceptions opt out so that an example can be called: the Catalog module,
the Orders module and the endpoint the generator emits, which the author deletes with the rest of
the sample.

**Service-to-service messaging.** The skeleton has no message broker, by decision. A service
that needs integration events brings its own broker, outbox and idempotent consumer.

**Caching.** Redis is a health-checked dependency only.

## Stack

.NET 11, PostgreSQL, Redis, MongoDB and blob storage, with container-backed integration
tests. Serilog for structured logging; traces and log export over OTLP when
`OTEL_EXPORTER_OTLP_ENDPOINT` is set, which the local stack points at an Aspire dashboard on
http://localhost:18888.

## Documents

- [AGENTS.md](AGENTS.md) — the working conventions, and which of them a test enforces.
- [deploy/README.md](deploy/README.md) — the home server: setup, backup, restore.
- [.claude/rules/](.claude/rules/) — the detailed, path-scoped rules behind those conventions.
- [docs/roadmap.md](docs/roadmap.md) — the steps, what is built and what is next.
- [docs/architecture-map.md](docs/architecture-map.md) — the architecture the pipeline reads.
- [docs/adr/](docs/adr/) — the reasoning behind the irreversible choices.
- [docs/idea-brief.md](docs/idea-brief.md) — the problem and the open questions.

## Licence

None. All rights reserved.
