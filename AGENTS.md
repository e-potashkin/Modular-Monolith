# Modular Monolith — working conventions

One deployable application, several independent modules, strict boundaries between them.
This file is the rule set.

## Layout

```
src/Host/ModularMonolith.Host          HTTP host; also the migration runner (`-- migrate`)
src/SharedKernel/*.Domain              entities, domain events, abstractions — depends on nothing
src/SharedKernel/*.Application         CQRS contracts, pipeline behaviours, event bus contracts, feature flags
src/SharedKernel/*.Infrastructure      persistence, event dispatch and delivery, health checks, migration targets
src/SharedKernel/*.Api                 module discovery, base controller, exception handler, telemetry, start modes
src/SharedKernel/*.TestUtilities       shared fixtures
src/Modules/<Module>/                  one folder per module, five projects + tests/
shared/ModularMonolith.Contracts       the public wire contract, one folder per module;
                                       the only packable project
tests/ModularMonolith.ArchitectureTests  the boundary rules, enforced
tests/ModularMonolith.Host.Tests       the skeleton smoke test, both modules together, the latency figures
.template/module/                      the generator: template, wrapper, CI job body
.template/module/verify/               the scripts that check the generator
new-module                             the short spelling of the generator's wrapper
solution-filters/<Module>.slnf         one per module; template content, so `dotnet new` writes it
Dockerfile, docker-compose*.yml        the image, and two compose projects
deploy/                                the home server deployment: compose file, scripts, guide
```

## The rules that matter

1. **A module owns its schema.** One PostgreSQL schema per module, and no shared one.
2. **A module owns its migrations.** They live in the module's Infrastructure project, never in a
   central migrations project.
3. **Each context's migrations-history table lives in its own schema**, under EF Core's default
   name. Two contexts in one database track their migrations independently — this was measured,
   not assumed.
4. **A module never reads another module's tables.** Cross-module data moves through a service
   contract or a module event, both in the owning module's `Contracts` project.
5. **Two different contracts, two different places.** A module's own
   `ModularMonolith.Modules.<Module>.Contracts` is the **module-to-module** boundary, and the
   boundary suite lets a sibling module reference it. `shared/ModularMonolith.Contracts` is the
   **public wire contract** its HTTP callers bind to, one folder per module, and it is the only
   project that ships as a package. A module's presentation layer uses its own folder there and no
   other module's. An architecture test enforces it.
6. **No cross-schema foreign keys.** Referential integrity between modules is the application's job.
7. **A shared entity mapped by more than one context** is excluded from all but the owning
   context's migrations with `ExcludeFromMigrations`.
8. **The domain layer references no library that can be swapped.** It does not reference the
   mediator or the ORM. An architecture test enforces both.

**Which of these a test actually enforces.** Rule 8 is enforced for the shared kernel by
`tests/ModularMonolith.ArchitectureTests/LayeringTests.cs`, together with the application layer not
reaching infrastructure or the API. For modules, `ModuleBoundaryTests.cs` enforces six rules over
every module present — R1 every project under `src/Modules/` is a declared dependency of the host,
R2 a module's domain references neither the mediator nor the ORM (rule 8), R3 no module reaches
into another module's internals though its contracts are open (rule 4), R4 a module's application
project does not reference the shared kernel's Infrastructure, R5 every module source file's
namespace matches its folder, and R8 no two modules' `Contracts` dependencies form a cycle. The
number 7 is retired and not reused. `SampleMarkerTests.cs` adds R6 over `src/` and `shared/` as a whole: no file
still carries the generator's sample marker. They stopped being vacuous when the first module
landed, and each one also has a test that fails against a deliberately broken fixture.

`ModuleOwnershipTests.cs` checks what a module owns. Each rule runs once per folder under
`src/Modules/`, so a new module is checked without an edit, and a folder that discovery does not see
fails:

- **R2, further** (rule 8). A module's domain references only the runtime, `ErrorOr` and
  `SharedKernel.Domain`, so not another module's `Contracts` either. It reads no clock, file,
  network, console, random number or environment: the moment of a change is a parameter.
- **R9** (rules 1, 4, 6 and 7). A module's context maps no table or view of another module. A table
  outside its schema that no module owns is excluded with `ExcludeFromMigrations`. No foreign key
  leaves the schema.
- **R10** (rule 5). A module's presentation layer uses only its own folder of
  `shared/ModularMonolith.Contracts`, and no other layer uses the wire contract at all.
- **R11** (rule 4). No SQL text of a module names another module's schema. The check reads string
  literals, so it does not see a schema name put into the text at run time.

Four more classes in that suite have no rule number. `ModuleShapeTests` checks that no command
handler has a base class, and that an aggregate has one factory that returns `ErrorOr<T>`, no public
constructor and no public setter. It also checks that a value object is a sealed class with no public constructor, no public
setter and one factory that returns `ErrorOr<T>`. `ModuleDocumentTests` checks that each module
has a README, that the README names only types and members that exist, and that the context map in the
root `README.md` shows exactly the dependencies between modules. A drawing in a README is a Mermaid block,
and the names in it are checked too: `Type.Member`, a name of two or more joined words, and each state of
a state diagram, which must be a value of an enum. Other fenced blocks are not read.
`IgnoredResultTests` compiles each module's source and fails when a statement drops an `ErrorOr` without
`_ =`. The compiled code does not show that difference. `RetiredTermsTests` fails when the code, the template or a rule file mentions machinery this
repository removed.

Rules 1 and 2 gained checks with the module generator, outside the architecture suite. Rule 1 is
enforced at startup — `ModuleRegistry` refuses two modules claiming one name or one schema, named
ordinal-ignore-case because a schema is the name lower-cased — and
`.template/module/verify/verify-migration.sh` asserts a history table in each module's own schema
after a pass over two modules. Rule 2 is **no longer enforced by the generator**, which writes no
migration at all: it does not know the schema the module's author is about to design, and a
migration of the sample entity would freeze a table they are going to delete. The author creates
the module's first migration with the command its README gives, and that command writes it into
the module's own Infrastructure project. `verify-migration.sh` runs that same command over two
generated modules and asserts the result, so the rule is checked where it now lives — in the
command and the README rather than in the generator.

Rule 3 is also no longer only a measurement: that script applies and reverts against a real server.

A rule nothing checks is a rule that erodes, so a new rule arrives with its check.

## Catalog and Orders are the worked examples, not samples

The generator emits a sample headed `// SAMPLE: delete this file`, and its author deletes it. The
Catalog and Orders modules are what that author's module should look like afterwards, so no file
under `src/` or `shared/` carries the marker — boundary rule R6 (`SampleMarkerTests`) fails the
build if one reappears, and the same rule checks that `.template/module/content/` still carries its
own. **A freshly generated module arrives with its markers and turns that suite red until its
author replaces the samples.** That is the rule working. The generator's own CI jobs never reach
this suite, but the repository's build does, so a change that commits a generated module stays red
until its samples are replaced.

Seven conventions are worked through rather than described. `ModuleShapeTests` fails when a row names
a type or member that does not exist. Copy these:

| Convention | Where |
|---|---|
| A factory that refuses a wrong aggregate, with every reason | `Product.Add`, returned by `AddProductCommandHandler`, and `Order.Place`, returned by `PlaceOrderCommandHandler` |
| A transition method whose refusal the handler returns | `Product.Discontinue`, returned by `DiscontinueProductCommandHandler` |
| A value object that cannot hold a wrong value | `Quantity.Create`, called by `PlaceOrderCommandHandler` and `PlaceOrderCommandValidator`, and `ProductName.Create`, called by `Product.Add` and `AddProductCommandValidator` |
| An aggregate owning a child collection | `Order.Lines`, mapped as an owned collection in `OrderConfiguration` |
| A domain event reaching a handler | `PublishProductDiscontinuedHandler` in the Catalog, which publishes `ProductDiscontinuedModuleEvent` |
| A service contract call | `IProductAvailabilityService`, called by `PlaceOrderCommandHandler` and `ConfirmOrderCommandHandler` |
| A module event reaching another module | `ProductDiscontinuedModuleEventHandler` in Orders |

A command handler holds its whole use case in one method: load, change, save once. It has no base
class, and two handlers with the same steps repeat them. One step lives elsewhere, and it is stated
rather than hidden: `DiscontinueProductCommandHandler` stores the change, and
`PublishProductDiscontinuedHandler` in the same folder publishes the module event after the save.

## Conventions

Detailed, path-scoped rules live in [`.claude/rules/`](.claude/rules/): `csharp.md`, `dotnet.md`,
`system-design.md`, `database.md`, `testing.md`, `performance.md`, `security.md`. This file stays
the short rule set; those carry the reasoning. Where the two disagree, this file wins and the rule
file is the thing to correct.


- **Where a file goes.** Every module groups its layers the same way: `Domain/{Entities,ValueObjects,
  Events,Errors}`, `Application/{Commands,Queries}/<UseCase>/` with `Common/` for what a use case shares,
  `Infrastructure/Persistence/`, `Api/Controllers/V<n>/`. The folder path is the namespace. One
  folder per use case, named for the use case. The error catalog is Domain, not Application. A
  folder appears when it holds something, not in advance. Detail and reasoning:
  [`.claude/rules/csharp.md`](.claude/rules/csharp.md).
- **Errors.** Handlers return `ErrorOr<T>`; no exceptions for expected failures. `ApiController`
  maps error type to status code, puts `code` in the `ProblemDetails` extensions and folds
  validation failures into `ValidationProblemDetails`. Do not map status codes in a module.
- **IDs.** GUID version 7, from `Guid.CreateVersion7()`, generated in the application. Never
  database-generated.
- **Persistence.** One `DbContext` per module, registered **scoped**, never pooled — a recycled
  context can carry state from one unit of work into the next.
- **No tenancy here.** The skeleton has no tenant registry, no per-request tenant and no
  per-tenant connection. A service that needs multi-tenancy brings it as a package and chooses its
  own isolation model; the skeleton does not choose one for it.
- **No authentication scheme or authorization policy is chosen here**, and for the same reason: a
  scheme and a policy are decisions of the service. The host leaves the pipeline position where a
  deployment adds its own. The shared `ApiController` carries `[Authorize]`, so every module
  endpoint requires an authenticated caller unless it opts out. Three recorded opt-outs exist: the
  Catalog example, the Orders example and the sample endpoint the generator emits. Each opts out on
  every endpoint with `[AllowAnonymous]`, by a deliberate decision: an example nobody can call
  teaches nothing. An author deletes the generator's opt-out along with the sample. Those three are
  the whole of it among module controllers; the host's health endpoints are anonymous by a separate
  decision and carry no
  module data. Anything else keeps the closed default, and `[AllowAnonymous]` is never added just
  to make a test pass.
- **Style is enforced by the build.** StyleCop runs through `StyleCop.ruleset` at the repository
  root, and `TreatWarningsAsErrors` makes every violation an error. Change a severity in the
  ruleset, not with a scattered `#pragma`; a scoped suppression carries a comment saying why.
- **Extension methods are C# 14 extension blocks** — `extension(IServiceCollection services) { … }`
  — not `this`-parameter methods. The receiver is not a parameter, so it carries no `<param>` tag.
- **Feature flags.** A command or query that should run only while a feature is on implements
  `IFeatureGatedRequest` and declares its own check; `FeatureFlagBehavior` runs it before
  validation, so a request for a feature that is off does not report the shape of its input.
  Flags come from the `FeatureFlags` configuration section and are off unless configuration says
  otherwise. A deployment that needs them live replaces `IFeatureFlags`.
- **Observability.** Serilog provides structured logging, read from configuration. Traces and log
  export are wired behind `OTEL_EXPORTER_OTLP_ENDPOINT`: set it and the service exports over OTLP,
  leave it unset and the service logs to the console only. The local stack points it at an Aspire
  dashboard on http://localhost:18888. A `LoggingBehavior` logs every request, its duration and the
  error codes it returned — codes and types only, never a description, which can carry caller input.
- **Migrations must be backward compatible.** The migration pass stops if the FIRST target fails
  and continues past a later failure, exiting non-zero either way. So between a failure and its fix
  the database can be part-migrated, with one application version serving it. Expand first,
  contract in a later release: add a column, backfill, switch the reads, and only then drop the old
  one.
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
docker compose -f docker-compose.infrastructure.yml up -d --wait   # dependencies, their own project
docker compose up -d --wait --build                                # the service, after the above
dotnet build ModularMonolith.slnx                             # warnings are errors
dotnet test --solution ModularMonolith.slnx                   # Microsoft.Testing.Platform
dotnet format ModularMonolith.slnx --verify-no-changes        # what CI checks
dotnet run --project src/Host/ModularMonolith.Host -- migrate # every module, in order
```

Generating a module (writes the module, its tests, its solution-filter file and its entries in the
solution and the host; exits 2 on a bad name, 3 on a name that collides). It writes **no
migration** — see "The generated module has no migration" below:

```bash
./new-module <Name> [--entity <EntityName>]
```

```bash
./new-module Billing --entity Invoice
```

```bash
./new-module Orders --entity Order
```

The entity defaults to the module name with one trailing `s` removed, and **must not end up equal
to the module name**: inside `ModularMonolith.Modules.Billing` a type also called `Billing` is
shadowed by the namespace and no use of it compiles. The generator refuses that pairing (exit 2)
and names the fix, rather than emitting a module that cannot build. `Orders` needs no `--entity`
for this reason — its default is `Order` — and the sample names the entity's own type throughout,
never an alias.

`new-module` at the repository root is a forwarding script and nothing more: it passes every
argument and every exit code to `.template/module/create-module.sh`, which is where the
generator's behaviour lives. Either spelling works, and both are the same program. Add behaviour
to the generator, never to the forwarder — a wrapper that grows rules of its own becomes a second
contract nothing verifies.

**`dotnet new mm-module` is not a substitute.** The template is real and installed, and it carries
the module's solution filter as content, so a bare `dotnet new` call does produce
`solution-filters/<Name>.slnf`. It produces nothing else beyond the eight projects: the solution
does not list them and the host does not depend on them, so the module builds and never serves.

The wrapper is what does that wiring, and `template.json` declares no post-action for it **because
the template engine cannot do it here**. Each point below was measured against this repository on
SDK 11.0.100, not assumed — re-measure before trusting them on a later SDK:

- The add-project-to-solution post-action chases project references and offers no way to stop it —
  `includeReferences` is accepted and ignored. On this repository it adds the module's Domain
  project, then tries to add the SharedKernel project that one references into a solution folder
  that already holds it, and fails. The wrapper's `dotnet sln add --include-references false` has
  no post-action equivalent.
- The add-project-reference post-action takes a literal path and **post-action arguments are not
  name-substituted**, so it cannot be told about a module whose name is only known at generation
  time. The host's five `ProjectReference` entries therefore stay the wrapper's job.
- The run-script post-action needs `--allow-scripts yes`; with the default it prompts, and under
  a non-interactive stdin it loops on invalid input and never runs. It would also need `/bin/sh`,
  because the template engine does not preserve the executable bit.

```
./new-module Billing --entity Invoice
├─ validates the name and the entity      exit 2, before anything is written
├─ refuses a name or schema that collides exit 3, before anything is written
├─ installs the template (--force)
├─ dotnet new mm-module                   also writes solution-filters/Billing.slnf
├─ adds the projects to ModularMonolith.slnx
├─ adds the host's dependency on the module
├─ reads back the solution, the host and the filter
└─ on failure, restores the checkout       exit 4 restored, 5 restore it by hand
```

**The generated module has no migration, by design.** The generator does not know the schema the
module's author is about to design, so creating one would freeze a table for the sample entity
that the author deletes along with the sample. The module's README gives the command that creates
the first one, and `report()` prints it as the next step. Until that migration exists, the
module's integration tests build their schema from the model, so they still prove the mapping; the
one test that proves the history table lands in the module's own schema skips itself and says why.
Creating the migration switches both over and nothing else changes.

It runs on Linux, macOS and Windows. On Windows use Git Bash or WSL: the wrapper is a shell
script, and it shells out only to tools all three platforms carry, plus the .NET SDK. The
verification scripts beside it need a POSIX environment — they use `rsync`, `python3` and `chmod`
semantics Git Bash does not reproduce — so run those under Linux, macOS or WSL.

The scripts in `.template/module/verify/` check the generator itself: `verify-template-engine.sh`
(instantiate the template with the real `dotnet new`), `verify-wrapper.sh` (name rules and
collisions), `verify-wrapper-rollback.sh` (wiring and the rollback seams), `verify-migration.sh`,
`verify-solution-filter.sh` and `verify-parity.sh` (a module the generator emits
into a scratch copy is exactly the template with its symbols substituted — Orders is no longer the
parity target, because this repository's modules are free to change after they are generated).
Each builds in a scratch copy of the repository and never writes the tracked tree.

```bash
for s in .template/module/verify/verify*.sh; do bash "$s" || echo "FAILED: $s"; done
```

Adding a migration to a module:

```bash
dotnet ef migrations add <Name> \
  --project src/Modules/<Module>/ModularMonolith.Modules.<Module>.Infrastructure \
  --startup-project src/Host/ModularMonolith.Host \
  --context <Module>DbContext \
  --output-dir Persistence/Migrations
```

## Pinned dependencies — read before upgrading

`MediatR` is pinned with an exact-version bracket in `Directory.Packages.props` because later
releases require a paid licence for commercial use. Raising the pin imposes that obligation on every
project generated from this skeleton. The library is
used only through SharedKernel abstractions so it can be replaced.

## This repository contains no employer or vendor information

No company names, product names, internal package prefixes, internal paths or internal table
names, in code, comments, commits or documents. Check before committing.

<!-- groma:start -->
<!-- groma-instructions-version: 2.0.0 -->
## Architecture map (Groma)

This map covers the project's parts, files, connections, and flows. It can be incomplete or out of date; then the code is right.

- Before searching code for structure, flows, or where changes go, use a separate shell call to run alone (no pipe or chain): `groma view --plain`.
- That starts at the top level; open any listed system, container, group, part, or flow with `groma view <id> --plain`.
- See a file's part and connections with `groma view <path> --plain`.
- Skip it for local edits in known files or unrelated work.
- Change `.groma/` only with the `groma` CLI (see `groma agent-instructions`).
<!-- groma:end -->

## Groma map colors and icons

Groma assigns no color or icon by itself. When you add or curate a Groma element or group, set
`--color` and `--icon` in the same change.

- **Color shows ownership.** Blue: the host and the shared kernel. Orange: Catalog. Violet: Orders.
  Yellow: the database. Pink: the module generator. Red: external systems.
- A module's group, its components and its database schema all take the module's color. An actor
  takes the color of the part it uses.
- Groma has six colors and all are in use. A new module shares one; choose a color that no
  neighbouring module has.
- **Icon shows the area a part is about, not what the part does.** An order query takes `order`, not
  `search`. Reuse the icon the same role has in another module: `api` for the HTTP API, `contract`
  for the wire contract, `plugin` for the module registration, `database` for persistence and
  `table` for the schema.
