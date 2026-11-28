---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-11-27"
feature_size: "M"
target_surfaces: [cli, backend-service]
---

# Software Architecture Document — module-generator

## 1. Introduction and goals

**Intent.** A module author adds a module to a service built from this skeleton with one command,
and gets a module that builds, boots, migrates and is already reachable. The conventions the
skeleton records in prose are carried by generated code and enforced by tests, so an author
inherits them rather than remembering them. The generator is proved by producing the first real
module of this repository, and by continuous integration regenerating a module on every run.

**Top-3 quality goals (1-liners; full scenarios in §10):**

1. Correctness of the wiring — a generated module is discovered, routed and migrated, or the
   command fails; it never reports success over a half-made module.
2. Resistance to drift — the generator breaks the build on the day the skeleton changes under it,
   not months later when someone next runs it.
3. Reversibility of a failed run — a refusal or a failure leaves the checkout exactly as it was.

**Stakeholders.**

| Role | Interest | Sign-off owner? |
|---|---|---|
| Module author | Creates modules; inherits the conventions the generator carries | No |
| Skeleton maintainer | Changes the shared code the generator writes against | Yes |
| Continuous integration | Exercises the generator on every change | No |

## 2. Constraints

**Technical.**
- .NET 11 / C#, `net11.0`, SDK pinned by `global.json` to `11.0.100` with `latestFeature` roll-forward
- ASP.NET Core with controllers, not minimal APIs
- EF Core 11 over PostgreSQL (Npgsql 11), migrations owned by each module
- MediatR 12.5.0 and MassTransit 8.5.12, both pinned below their commercial lines ([`docs/adr/0005`](../../adr/0005-pin-free-library-versions.md))
- Solution format `.slnx`; central package management through `Directory.Packages.props`
- `TreatWarningsAsErrors` and `EnforceCodeStyleInBuild` are on, so generated code must satisfy
  `.editorconfig` and `dotnet format --verify-no-changes` or it fails the build
- `dotnet sln <file>.slnx add --solution-folder` works on this SDK; the template engine's own
  add-to-solution post action does not handle `.slnx` reliably

**Organisational.**
- One developer; no deadline
- This is roadmap step 3, ahead of the Orders module, which this work produces

**Conventions.**
- [`AGENTS.md`](../../../AGENTS.md) is the rule set; [`docs/adr/`](../../adr/) holds the reasoning
- Handlers return `ErrorOr<T>`; no exceptions for expected failures
- Identifiers are GUID version 7, generated in the application, never by the database
- One `DbContext` per module, registered scoped, never pooled
- One schema per module plus `core`; no cross-schema foreign keys; no module reads another
  module's tables
- TUnit with `TUnit.Assertions`; Testcontainers and Respawn for integration tests

**Regulatory / external.**
- No employer or vendor information may enter this repository — no company names, product names,
  package prefixes, internal paths or internal table names, in code, comments or documents.

## 3. Context and scope

The generator is a development-time tool. A module author runs one command and the repository
gains a module; nothing about the generator is present at runtime. What *is* present at runtime is
the change it depends on: the host discovers its modules instead of being handed a list, and
refuses to serve traffic when it finds none.

<!-- brownfield: when this document was written `docs/architecture-map.md` was stale (reflecting
     a8f4c65) and its conventions section described an `Add<Module>Module` registration contract
     that was never built, so the layout was read directly instead. That map has since been
     corrected under spec AC-16: it now describes the instance `IModule` and discovery from the
     dependency manifest. Its `reflects_commit` still predates this work — regenerating it is
     `survey`'s job, not a hand edit. -->

**External systems (in / out):**

| Actor or system | Type | Interaction |
|---|---|---|
| Module author | Person | Runs the generator; reads and edits the module it produces |
| Skeleton maintainer | Person | Changes the shared code the generator writes against |
| Continuous integration | System (external) | Generates a throwaway module and builds it on every change |
| .NET SDK | System (external) | Provides the template engine, the solution and reference commands, and the build |
| PostgreSQL | System (external) | Receives the generated module's schema and migrations |

**C4 Context (L1):**

```mermaid
C4Context
    title module-generator — System Context

    Person(author, "Module author", "Adds a module to a service built from this skeleton")
    Person(maintainer, "Skeleton maintainer", "Changes the shared code modules are written against")

    System(generator, "Module generator", "One command that creates a wired, building, migrating module")
    System(repo, "Modular monolith repository", "The skeleton: host, shared kernel, modules, tests")

    System_Ext(sdk, "NET SDK", "Template engine, solution and reference commands, build and test")
    System_Ext(ci, "Continuous integration", "Regenerates a module on every change and builds it")
    System_Ext(db, "PostgreSQL", "Holds each module's schema and migration history")

    Rel(author, generator, "Runs with a module name")
    Rel(generator, sdk, "Instantiates the template, edits the solution and references")
    Rel(generator, repo, "Creates the module and wires it in")
    Rel(maintainer, repo, "Changes the shared code")
    Rel(ci, generator, "Generates a throwaway module into a scratch copy")
    Rel(repo, db, "Applies each module's migrations")
```

## 4. Solution strategy

**Top strategic choices (the seeds for ADRs):**

1. **A module is an object, not a static shape** — the module contract becomes an instance
   interface with a base class supplying defaults, replacing the static-abstract interface the
   skeleton has today. A base class is what makes a generated module short: it carries the
   presentation assembly, the schema, the migration order and two empty pipeline hooks, so a
   generated module states only its name and its registrations. A static interface can carry no
   defaults, so every module would restate every member. → ADR-0001.
2. **Discovery replaces registration** — the host finds its modules among the dependencies it
   declares, read from the dependency manifest the build emits. The alternative the skeleton has
   today is an array in the host that a human edits for every module, and editing it mechanically
   is the most failure-prone part of generating a module. Removing the edit beats automating it.
   → ADR-0002.
3. **Derive what would otherwise be coordinated** — a module's schema is its name lower-cased and
   its migration order is a shared default, so creating a module writes nothing into a file that
   other modules also write into. Together with discovery this leaves exactly two *existing*
   files that a new module changes — the solution listing and the host's dependencies — both
   edited by the SDK's own commands. A run also creates two things outside the module folder
   that nothing else owns: the module's entry in the solution, and its solution filter. Created
   files are recorded and removed by the rollback; edited files are the ones that can collide.
   → ADR-0003.
4. **The template creates; the wrapper wires** — the template only ever writes new files. Every
   change to a file that already exists is made by the wrapper through `dotnet sln add` and
   `dotnet add reference`, each verified and each undone on failure. This is not an ADR because
   nothing outside the generator depends on it, but it is the choice that makes the rollback in
   AC-07 possible: the template engine's post actions cannot edit arbitrary files, cannot undo
   themselves, and its add-to-solution action does not handle `.slnx` reliably.
5. **Rules are enforced once, over whatever is there** — the boundary rules live in the existing
   architecture-test project rather than being generated into each module, so a module written by
   hand is covered and deleting a module's own tests cannot delete a rule. The suite finds modules
   the same way the host does, and carries one further rule: every project under `src/Modules/`
   must be a declared dependency of the host. A module sitting on disk unwired therefore fails the
   suite instead of escaping it. → ADR-0004.
6. **A host with no modules is misconfigured** — the host refuses to serve traffic when discovery
   finds nothing, because the failure it replaces is silent: a healthy host answering nothing. The
   migration pass is exempt, so a service with no module yet can still migrate the platform
   tables. → ADR-0005.

## 5. Building block view

Layered per module, as the skeleton already is: domain, application, infrastructure, presentation,
plus a contracts project holding what other modules may use. The generator adds no layer and no
pattern — it writes the layers the skeleton already defines, which is the point: anything the
generator invents is something a module author then has to unlearn.

**Internal decomposition:**

```
.template/module/                       the generator (cli surface)
├── .template.config/template.json      symbols, conditional sources, no post-actions
├── create-module.sh                    the wrapper: validate, generate, wire, verify, roll back
└── content/                            what the template writes, token-substituted
    └── src/Modules/ModuleName/         the five projects plus tests/

src/Host/ModularMonolith.Host/          unchanged, tests included
src/SharedKernel/…Api/Modules/          the module contract, base class and discovery
tests/ModularMonolith.ArchitectureTests the boundary suite: discovers modules as the host does,
                                        and asserts every src/Modules/ project is wired
solution-filters/<Module>.slnf          one per generated module; created, and rolled back
```

**C4 Container (L2):**

```mermaid
C4Container
    title module-generator — Containers

    Person(author, "Module author")
    Person(maintainer, "Skeleton maintainer")

    Container_Boundary(repo, "Modular monolith repository") {
        Container(cli, "Module generator", "dotnet new template and bash wrapper", "Creates a module and wires it into the solution and the host")
        Container(api, "API host", "ASP.NET Core on net11.0", "Discovers modules, routes requests, applies migrations in migrate mode")
        Container(sk, "SharedKernel", "C# library set", "Module contract, discovery, persistence registration, migration runner")
        Container(mod, "Generated module", "C# library set", "Domain, application, infrastructure, presentation, contracts")
        Container(arch, "Architecture tests", "TUnit and NetArchTest", "Scans every module present and asserts the boundary rules")
    }

    System_Ext(sdk, "NET SDK", "Template engine, solution and reference commands")
    System_Ext(ci, "Continuous integration", "Regenerates a module into a scratch copy on every change")
    ContainerDb(db, "Application database", "PostgreSQL", "One schema per module plus core")

    Rel(author, cli, "Runs with a module name")
    Rel(cli, sdk, "Instantiates the template, edits the solution and references")
    Rel(cli, mod, "Creates")
    Rel(api, sk, "Uses")
    Rel(api, mod, "Discovers and routes to")
    Rel(mod, sk, "Uses")
    Rel(sk, db, "Applies migrations, reads and writes")
    Rel(arch, mod, "Asserts the rules against")
    Rel(maintainer, sk, "Changes")
    Rel(ci, cli, "Generates a throwaway module")
```

## 6. Runtime view

### Flow 1 — generating a module

```mermaid
sequenceDiagram
    actor Author as Module author
    participant Wrapper as Generator
    participant Engine as Template engine
    participant Sln as Solution and host project
    Author->>Wrapper: run with a module name
    Wrapper->>Wrapper: validate the name, check the three collision sites
    alt the name is invalid or already present
        Wrapper-->>Author: refuse, naming the rule or the collision, nothing written
    else the name is free
        Wrapper->>Engine: instantiate the template
        Engine-->>Wrapper: the module's files
        Wrapper->>Sln: list the projects, make the host depend on the module
        Wrapper->>Sln: write the module's solution filter
        Wrapper->>Sln: read back and confirm each change took effect
        alt a change did not take effect
            Wrapper->>Sln: undo every change, delete the module folder and the filter
            Wrapper-->>Author: report which change failed; no success
        else every change took effect
            Wrapper-->>Author: list what was created and changed, and the elapsed time
        end
    end
```

### Flow 2 — a module being discovered at startup

```mermaid
sequenceDiagram
    participant Host as API host
    participant Manifest as Dependency manifest
    participant Module as Generated module
    participant Runner as Migration runner
    Host->>Manifest: read the declared dependencies
    Manifest-->>Host: the libraries this host was built against
    Host->>Host: keep those named as modules, load them
    alt none is a module
        Host-->>Host: serving refuses to start, naming what was searched and found
        Host->>Runner: migration pass still runs
    else at least one module
        Host->>Module: ask it to register its services
        Module->>Host: registers its data access and its migration target
        Host->>Module: add its controllers to the pipeline
        Host->>Runner: core first, then every module
    end
```

### Flow 3 — continuous integration regenerating a throwaway module

```mermaid
sequenceDiagram
    participant CI as Continuous integration
    participant Scratch as Scratch copy of the repository
    participant Gen as Generator
    participant Build as Build and test
    Note over CI,Scratch: the tracked working tree is never written to
    CI->>Scratch: copy the repository
    CI->>Gen: generate a throwaway module into the copy
    Gen->>Scratch: create the module and wire it in
    CI->>Build: build the copy
    CI->>Build: run the suites that need no external dependency
    alt the module does not build, or a suite fails
        Build-->>CI: report what broke
        CI-->>CI: fail the change that caused it
    else everything passes
        Build-->>CI: green
        CI->>Scratch: discard
    end
    Note over CI,Build: budgeted at five minutes; no database container is started
```

### Flow 4 — calling a generated module's example operation

```mermaid
sequenceDiagram
    actor Caller
    participant Test as Generated integration test
    participant Host as API host
    participant Module as Generated module
    participant Store as Application database
    Note over Test,Host: the skeleton supplies no authentication scheme; the test supplies one where it needs a caller's identity
    Test->>Host: start, with and without an authentication scheme
    Host->>Module: discover and register
    Host->>Store: apply the module's migrations
    alt no authentication scheme is configured
        Caller->>Host: invoke the example operation
        Host->>Module: route to the module's handler, because the sample opts out of authorization
        Module-->>Host: a result rather than an exception
        Host-->>Caller: confirm
    else the caller is authenticated
        Caller->>Host: invoke the example operation
        Host->>Module: route to the module's handler
        alt the request fails validation
            Module-->>Host: a validation failure, carried as a result rather than thrown
            Host-->>Caller: reject, naming each field that failed and why
        else the request is valid
            Module->>Module: build the entity with an application-generated identifier
            Note over Module,Store: persists the example entity in the module's own schema
            Module->>Store: write
            Store-->>Module: written
            Module-->>Host: a result rather than an exception
            Host-->>Caller: confirm
        end
    end
```

### Flow 5 — the boundary suite checking every module

```mermaid
sequenceDiagram
    participant Suite as Boundary suite
    participant Host as API host dependencies
    participant Disk as Projects under src/Modules
    participant Modules as Discovered modules
    Suite->>Host: read the declared dependencies, as the host does
    Host-->>Suite: the modules the host was built against
    Suite->>Disk: list every module project present
    alt a module on disk is not a declared host dependency
        Suite-->>Suite: fail, naming the module that nobody wired in
    else every module on disk is wired
        loop for each discovered module
            Suite->>Modules: inspect the module's assemblies
            alt the domain depends on the mediator, or the module reaches another module internals
                Modules-->>Suite: the violating types
                Suite-->>Suite: fail, naming both the module and the rule
            else the module respects the rules
                Modules-->>Suite: no violation
            end
        end
    end
    Note over Suite,Modules: the rules live here, so deleting a module own tests removes none of them
```

### Coverage

Every §4 user story, and every §5 acceptance criterion, maps to a flow, a branch, or an explicit
non-runtime reason.

| User story | Flow |
|---|---|
| US-01 Create a module in one command | Flow 1 |
| US-02 Inherit the conventions | Flows 4 and 5 |
| US-03 Be stopped before a half-made module exists | Flow 1, refusal branches |
| US-04 See the wiring that was done | Flow 1, verification and rollback branches |
| US-05 Learn the day the template stops matching | Flow 3 |
| US-06 Be told when no module was found | Flow 2, refusal branch |
| US-07 Prove the generator on the first real module | Flows 1 and 2 |
| US-08 Work on one module at a time | non-runtime — see below |

| AC | Shown by |
|---|---|
| AC-01 | Flow 1, happy path |
| AC-02 | Flow 4, authenticated branch |
| AC-03 | Flow 5, violation branch |
| AC-04 | Flow 4, validation branch (the example shows validation being enforced); the rest of AC-04 is read, not executed |
| AC-05 | Flow 1, invalid-name branch |
| AC-06 | Flow 1, collision branch |
| AC-07 | Flow 1, rollback branch |
| AC-08 | Flow 1, final message |
| AC-09 | Flow 3 |
| AC-10 | Flow 2, refusal branch and the exempt migration pass |
| AC-11 | Flow 2, discovery from the manifest |
| AC-12 | Flow 4, unauthenticated branch |
| AC-13 | Flow 2, the migration pass applying the platform tables first |
| AC-14 | non-runtime — opening a solution filter and building is a build-time action |
| AC-15 | non-runtime — where test projects sit is a layout property, checked by inspection |
| AC-16 | non-runtime — whether a document matches the code is checked by reading both |
| AC-17 | non-runtime — a process criterion about how the Orders module comes to exist |

### Flagged for design

- Flow 3 introduces a scratch copy of the repository as a participant, and Flow 5 introduces the
  boundary suite reading the host's declared dependencies. Neither is drawn as a container in §5;
  both are build-time participants rather than deployed ones, so no container is proposed, but
  `design` should confirm that reading is intended.

## 7. Deployment view

Nothing about the generator is deployed; it runs on a developer's machine and in the build. The
feature does change deployed behaviour in one way: a host built with no module refuses to serve
traffic, which turns a silent misconfiguration into a failed rollout. The migration pass is
deliberately exempt, so the migration job in a deployment is unaffected by the rule.

**Monitoring:**
- The refusal is a startup failure with a message naming what was searched and what was found; it
  surfaces as a container that never becomes ready, not as a running service answering nothing.
- No new metric. The generator has no runtime presence to measure.

**Scaling thresholds:**
- Discovery reads the dependency manifest once at startup and is linear in the number of declared
  libraries; it is not a scaling concern at any plausible module count.
- The generate-and-build job grows with the solution, not with the module count, because it
  generates one module into a scratch copy regardless of how many already exist.

## 8. Crosscutting concepts

| Concept | Convention | Where defined |
|---|---|---|
| Module registration | An instance contract with a base class supplying defaults; nothing self-registers beyond what the host declares a dependency on | ADR-0001, `SharedKernel.Api/Modules/` |
| Module discovery | The dependency manifest the build emits, filtered by the module naming convention | ADR-0002 |
| Schema naming | A module's schema is its name lower-cased; `core` holds the platform tables | ADR-0003, `Schemas` |
| Migration order | Platform tables at 0, every module at a shared default; order between modules is immaterial because no module's migration depends on another's | ADR-0003 here; [`docs/adr/0006`](../../adr/0006-migration-failure-policy.md) |
| Boundary enforcement | One repository-wide suite scanning every module present | ADR-0004 |
| Startup validation | A host that discovers no module refuses to serve; the migration pass is exempt | ADR-0005 |
| Error handling | Handlers return `ErrorOr<T>`; the shared base controller maps error type to response | `AGENTS.md`, `ApiController` |
| Authorization | The shared base controller requires an authenticated caller, and the skeleton supplies no scheme. The generated example is the one opt-out: it carries `[AllowAnonymous]` so a fresh module is callable before a scheme exists, with a comment saying it goes when the sample does | `ApiController`, `OrdersController`; spec §5 AC-12 |
| ID strategy | GUID version 7 generated in the application | `AGENTS.md` |
| Generated-code marking | Every file of the generated example opens with a comment naming it a sample to delete | here |
| Rollback | The wrapper verifies each change it makes to an existing file, and on failure undoes those changes and deletes everything it created — the module folder and the solution filter | §4 choice 4 |

## 9. Architecture decisions

| # | Title | Status | Section |
|---|---|---|---|
| 0001 | Make the module contract an instance interface with a base class | Accepted | §4 |
| 0002 | Discover modules from the dependency manifest instead of an explicit list | Accepted | §4 |
| 0003 | Derive a module's schema and migration order from its name | Accepted | §4 |
| 0004 | Enforce the boundary rules in one suite that scans every module | Accepted | §4 |
| 0005 | Refuse to serve traffic without a module, and exempt the migration pass | Accepted | §4 |

ADR files live under `docs/features/module-generator/adr/NNNN-<title>.md`.

## 10. Quality requirements

**QG-1. Correctness of the wiring**
- **When:** a module author generates a module and starts the service.
- **Then:** 100% of generated modules are discovered and routed at startup, and the generated
  module builds with 0 warnings and 0 formatting differences.
- **How verify:** the generate-and-build job asserts the module is registered; the build and
  formatting steps of the automated build cover the rest.

**QG-2. Resistance to drift**
- **When:** a skeleton maintainer changes the shared code a generated module depends on.
- **Then:** the automated build generates a throwaway module, builds the solution with it, proves
  the host would discover it, checks its formatting and runs the suites that need no external
  dependency, adding ≤ 5 min to the build, and fails that change if the module no longer fits.

  > The budget was three minutes until 2026-11-29, when the review required the job to build the
  > whole solution and assert discovery, and the generator began creating the module's initial
  > migration. See spec §6, which carries the same figure and the same reason.
- **How verify:** the generate-and-build job, measured by job duration in the build history.

**QG-2b. Cost of a first module on a cold machine**
- **When:** a developer clones the repository and generates their first module.
- **Then:** they reach a building module in ≤ 5 min including restore and build.
- **How verify:** duration of the generate-and-build job on a cold runner.

**QG-3. Reversibility of a failed run**
- **When:** the generator refuses a name, finds a collision, or a wiring change does not take
  effect after the module files were written.
- **Then:** the checkout is left exactly as it was, and the command does not report success; a
  successful run instead reports every file created and changed, in ≤ 30 s excluding package
  restore.
- **How verify:** a test that runs the generator against a prepared collision and asserts the
  working tree is unchanged; the elapsed time the command reports, taken on the
  generate-and-build job's runner.

## 11. Risks and technical debt

| Risk / debt | Severity | Mitigation | Owner |
|---|---|---|---|
| The template's sources are excluded from the solution, so nothing compiles or formats them. Drift is caught only by the generate-and-build job | Medium | The job is not optional and runs on every change; a template that stops producing buildable code fails the build that caused it | Skeleton maintainer |
| Replacing the module contract touches the host, the shared kernel and the boundary tests at once, so this step is not parallel-safe with any other roadmap step | Medium | It takes a wave of its own in the roadmap's execution path; no other step may run beside it | Eugene Potashkin |
| Deriving the example entity from the module name reads badly for names that do not singularise. `Inventory` yields `Inventor` under a trailing-s rule | Low | The author may override the entity name when generating; the derived value is a default, not a constraint | Module author |
| The rollback deletes files the generator created. A bug in it could delete more than it wrote | Medium | The rollback removes only the module folder it created and the two changes it recorded making; it never deletes by pattern | Eugene Potashkin |
| A generated module's example reaches production unchanged, carrying a demonstration endpoint | Low | Every example file opens with a comment naming it a sample to delete; the first real module replaces it | Module author |

| The smoke test now registers a module of its own, so it covers a host with a module rather than a bare one. This reverses the spec's default of a configuration switch, which would have put an escape hatch in production code | Open question | Accepted deliberately in ADR-0005; revisit only if a module-less service is ever a real deployment | Tech Lead |
| Open architectural decision: does the generated example stay once the author writes real code, or is deleting it their first task? Default: each example file opens with a comment naming it a sample to delete | Open question | Resolve before `sdd:tasks` | Eugene Potashkin |
| A module contract with no pipeline hook means a module still cannot add middleware or map its own routes. Deferred rather than designed in, because nothing upstream asks for it | Low | Add a hook when a module needs one; the contract is additive | Eugene Potashkin |

**Accepted debt (acceptable now, plan to fix later):**
- The use-case template is roadmap step 7 and not built here, so a module author writes the second
  and later commands by hand, copying the generated example.
- `docs/architecture-map.md` had a conventions section describing a registration contract that
  was never built. It was corrected under spec AC-16 and now describes the contract the code uses.
  What remains is that its `reflects_commit` predates this work: the map is not regenerated here,
  because `survey` is the stage that does that.

## 12. Glossary

| Term | Meaning |
|---|---|
| Module | One bounded context inside the monolith: its own schema, its own migrations, five projects |
| Module author | A developer adding a module; the generator's primary user |
| Skeleton maintainer | A developer changing the shared kernel, the host or the build configuration |
| Generator | The template plus the wrapper command that drives it |
| Generated module | What the generator produces, before the author writes any domain code |
| Vertical slice | The example reaching every layer of a generated module: an entity, a command and its handler, a stored row, one endpoint |
| Wiring | The two changes a new module needs outside its own folder: the solution listing, and the host's dependency on it |
| Boundary suite | The repository-wide tests that scan every module present and assert the rules |
| Solution filter | A saved subset of the solution holding one module, the shared code it depends on and that module's tests, and no other module. The host is excluded because it references every module |
| Reserved name | A module name the generator refuses because the platform already uses it |
| Drift | The generator still runs, but produces a module that no longer matches the skeleton |
| Dependency manifest | The file the build emits listing what the host was built against; the source discovery reads |
