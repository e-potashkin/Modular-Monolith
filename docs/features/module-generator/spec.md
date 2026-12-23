---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-11-27"
feature_size: "M"
---

# Spec — module-generator

> **Glossary:** [CONTEXT](./CONTEXT.md)
> **Reference module / docs / channels used:** `AGENTS.md`, `docs/architecture-map.md`,
> `docs/roadmap.md` (step 3), `docs/adr/0004-module-owned-migrations.md`,
> `docs/adr/0006-migration-failure-policy.md`, the SharedKernel sources under
> `src/SharedKernel/`, `src/Host/ModularMonolith.Host/Program.cs`,
> `tests/ModularMonolith.ArchitectureTests/LayeringTests.cs`.

## 1. Context

`src/Modules/` is empty. Creating the first module by hand means writing five projects and three
test projects, and then making four separate edits to files that already exist: the solution file,
the schema list, the host's module array and the module's own persistence registration. Every one
of those steps encodes a convention that today lives only in `AGENTS.md` as prose. A module author
who misses one gets a module that compiles but does not migrate, or that registers its history
table in the wrong schema, or that never reaches the routing pipeline at all. None of those
mistakes fails a build.

The repository is about to grow its first real module, and the roadmap already carries this work
as step 3. Building the generator first means the first module is produced by it, which is the
only honest test of whether the conventions can in fact be carried mechanically. Building it after
would mean a hand-made module becomes the reference that the generator is then fitted to.

**The committed approach.** One command creates a module that builds, boots and is already wired
into the host, with no manual edit left to the module author. The host finds its modules by
convention rather than from a list anyone maintains, so adding a module is a matter of the module
existing and being referenced, not of remembering to register it. The generated module arrives
with a working example reaching through every layer, and continuous integration generates a
throwaway module into a scratch copy of the repository on every run, so the generator fails loudly
on the day the skeleton changes under it. The boundary rules are not generated per module: they
live once as a suite that scans every module present, so a module created by hand is covered too
and deleting a module's own tests cannot remove a rule. The repository layout is corrected first, in this same work, because
the template encodes paths: a module keeps its tests inside its own
folder, so a module is one directory that can be read or deleted whole, while the host's and the
shared kernel's tests stay in the repository's shared test folder. That split is written down
rather than left implied. Each generated module also brings a solution filter holding that
module, the shared code it depends on and the module's own tests, so a developer can open one
module rather than every module. The filter excludes the host: the host references every module,
so including it would build them all and defeat the filter. The host project keeps its name.

Traceability. An earlier generator from an unrelated codebase was read for its shape only — the
layer layout, the idea of optional layers, and the convention-based discovery that removes the
maintained list. Nothing is carried over from it: it targets a different solution file format, a
different module-registration contract and a different naming scheme, and it contains third-party
identifiers that must not enter this repository. Its discovery also probes the output directory
for assemblies and swallows per-assembly failures; neither is reproduced here.

The composition this feature settles. A module is an instance implementing the module contract,
with a base class supplying defaults, so a module declares only what differs from the default. The
base class derives the module's schema from its name, lower-cased so it matches the platform
schema's own spelling, and gives every module the same default migration order, which means
neither has to be written into a shared file when a module is created. The host finds its modules
at startup among the dependencies it declares, read from the dependency manifest the build emits
rather than from the host assembly's own reference list — a project reference whose types the host
never uses is absent from that list, so reading it would miss a correctly wired module. The only
thing creating a module changes outside its own folder is the solution listing and the host's
dependency on it, both performed by the platform's own command-line tools rather than by editing
text. A host that finds no module refuses to serve traffic; it still runs a migration pass, so a
service with no module yet can apply the platform's own migrations.

Decision override: the host no longer receives its modules explicitly — rationale: the explicit
array documented in `AGENTS.md` and in the module registry is a list a human must edit for every
module, and editing it mechanically is the most failure-prone part of generating a module. Finding
modules by convention removes the edit rather than automating it. The decision that replaces it is
narrower than blanket self-registration: a module is found only if the host declares a dependency
on it, and a host that finds none refuses to start. `design` records this as an architecture
decision and updates `AGENTS.md` and the architecture map with it.

Decision override: this work runs before the Orders step rather than after it — rationale: the
roadmap's dependency graph requires the template to mirror a real module, and it is honoured in
substance instead of in order, because the generator produces the Orders module itself rather than
copying a hand-written one. Two consequences are accepted with it. The roadmap step covered
module *and* use-case templates; only the module template is built here, so the step was split
and the use-case template became a step in its own right. That step's execution zone was declared
disjoint from the host and the shared kernel, and this work touches both; it therefore cannot run
in parallel with the steps that zone was separated from, and takes a wave alone. The roadmap edge,
the wave table, the step numbering and the step's scope are corrected in the same change.

## 2. Goals

- A module author reaches a building, host-wired, migrating module in one command, without
  editing any existing file by hand.
- The conventions `AGENTS.md` records are carried by generated code and enforced by generated
  tests, so a module author inherits them rather than remembering them.
- The generator breaks the build when it no longer matches the skeleton, instead of quietly
  producing a module that does not fit.

## 3. Non-goals

- **Generating commands, queries or handlers inside an existing module.** That is a second
  template with its own decisions, and it is worth less until at least one module exists.
- **Removing or renaming a module.** Deleting a folder, dropping the solution entry and dropping
  the host's dependency is rare and obvious work; automating it buys little and can destroy code.
- **Generating cross-module contracts or integration events.** What one module exposes to another
  is a design decision belonging to the module author, not a shape a template can guess.
- **A central migrations project.** The reference keeps one; ADR-0004 and the module-owned
  migrations rule forbid it here, and nothing in this feature revisits that.
- **Creating the module's first migration.** The generator does not know the schema the module's
  author is about to design, and the only schema it could migrate is the sample entity's — a table
  the author deletes along with the sample. Generating one would mean the author's first act is
  removing a migration, and `database.md` forbids dropping a column in the release that stops
  writing it, so even that removal would not be a clean delete. The module's README carries the
  command instead, and `report()` prints it as the next step.
- **Splitting the host into a two-phase startup type.** The reference does this because its host
  framework requires it; minimal hosting is the current and correct shape here.
- **Working in any repository other than this skeleton.** The generator may be copied by a
  service built from the skeleton, but it is not packaged or versioned for outside use.

## 4. User stories

### US-01: Create a module in one command

**As a** module author
**I want** one command to produce a new module that already builds and runs
**So that** I spend my first hour on the domain instead of on plumbing

### US-02: Inherit the conventions instead of remembering them

**As a** module author
**I want** the generated module to arrive with a working example reaching every layer, and with
the boundary rules already checked by tests
**So that** I copy a correct pattern rather than reconstructing one from prose

### US-03: Be stopped before a half-made module exists

**As a** module author
**I want** the generator to refuse, and change nothing at all, when the name I chose is already
taken or is not a legal module name
**So that** a mistake costs me a message rather than a manual clean-up

### US-04: See the wiring that was done on my behalf

**As a** module author
**I want** the command to tell me exactly which existing files it changed, and to fail if any
intended change did not happen
**So that** I never believe a module is connected when it is not

### US-05: Learn the day the template stops matching the skeleton

**As a** skeleton maintainer
**I want** the automated build to generate a throwaway module and prove it still builds and runs
**So that** my change to the shared code breaks the generator in my own change, not months later

### US-06: Be told when no module was found

**As a** module author
**I want** the service to refuse to start when it finds no module at all
**So that** a mis-wired module fails at startup rather than answering nothing in production

### US-08: Work on one module at a time

**As a** module author
**I want** each module to come with a way to open and build just that module and the shared code
**So that** a growing module count does not slow down every build I run

### US-07: Prove the generator on the first real module

**As a** skeleton maintainer
**I want** the first real module of this repository to be produced by the generator
**So that** the template mirrors a module that genuinely exists, as the roadmap requires

## 5. Acceptance criteria

### AC-01 (US-01) — happy path

**Given** a module author working in a clean checkout of the skeleton, where no module of that
name exists
**When** they run the generator with a valid module name
**Then** the generator creates the module, connects it to the running service, and the solution
builds and its tests pass with no further edit by the author

The module arrives with **no migration**, so it owns no table until the author creates one — see
§3. Its tests pass regardless: they build their schema from the model, and the one that proves the
migrations-history table skips itself and says why. "No further edit" is about the wiring, which
is complete; the schema is the author's first piece of design, not the generator's.

### AC-02 (US-01) — happy path, the module is reachable

**Given** a module generated as in AC-01, started by its own generated test, which supplies the
authentication scheme the skeleton deliberately leaves to a deployment
**When** the test calls the module's example operation as an authenticated caller
**Then** the operation answers against the module's own schema

The generator creates no migration — see §3 — so a freshly generated module's schema comes from
its model, and the migration pass has nothing of the module's to apply. Once the author creates
the module's first migration, the same test runs against the schema that migration produces, and
`verify-migration.sh` is what proves the pass applies it into the module's own schema.

### AC-03 (US-02) — domain invariant violation

**Given** any module present in the repository, generated or written by hand, whose domain layer
has been made to depend on the mediator library, or which reaches into another module's internals
**When** the test suite runs
**Then** the repository-wide boundary suite, which scans every module present, fails and names
both the module and the rule that was broken

### AC-04 (US-02) — happy path, the example teaches the conventions

**Given** a freshly generated module
**When** the module author reads it
**Then** they find one example that runs from the incoming request through validation, a handler
returning a result rather than throwing, an entity with an application-generated identifier, and a
stored row in the module's own schema

### AC-05 (US-03) — invalid input

**Given** a module author who supplies a name that is empty, that is not one capitalised word
possibly joined with further capitalised words and digits, that is one of the names the platform
reserves for itself, or that differs only in capitalisation from a module that already exists —
which collides, because a module's schema is its name lower-cased
**When** they run the generator
**Then** the generator stops before writing anything, states which rule the name broke, and leaves
the checkout exactly as it was

### AC-06 (US-03) — invalid input, a collision in the wiring

**Given** a checkout where any one of the three places a module can already be present holds that
name — its own folder, the solution's list of projects, or the host's declared dependencies —
even when the other two do not
**When** the module author runs the generator for that name
**Then** the generator stops before writing anything and names which of the three collided

### AC-07 (US-04) — error, a wiring edit that did not take

**Given** a generation in which adding the module to the solution, or making the host depend on
it, does not take effect, after the module's own files have already been written
**When** the generator checks its own work before finishing
**Then** it reports which change did not take effect, undoes everything it did — the module folder
and any change that did take — so the checkout is as it was, and does not report success

### AC-08 (US-04) — happy path, the author is told what changed

**Given** a successful generation
**When** the generator finishes
**Then** it lists every file it created, every existing file it changed, and how long it took

### AC-09 (US-05) — cross-context

**Given** a skeleton maintainer who changes the shared code a generated module depends on
**When** the automated build runs on their change
**Then** the build generates a throwaway module into a scratch copy of the repository, leaving the
tracked files untouched, builds it and runs the suites that need no external dependency, and fails
that change if the generated module does not build or those suites do not pass

### AC-10 (US-06) — authorization

**Given** a service whose declared dependencies contain no module the service can recognise
**When** the service is started to serve traffic
**Then** it refuses to start and names what it searched and what it found, rather than starting
healthy with no module registered; started instead to apply migrations, it runs the pass normally,
so a service with no module yet can still migrate the platform's own tables

### AC-11 (US-01) — happy path, no list to maintain

**Given** a module author who has generated a module and made the host depend on it
**When** the service starts
**Then** the module is found and its operations answer, without the author having added it to any
list of modules kept by hand

### AC-12 (US-02) — the generated example is callable, and says why

**Given** a generated module's example operation, in a deployment that has supplied no
authentication scheme
**When** a caller invokes it
**Then** the operation answers, because the example opts out of authorization explicitly, and the
opt-out carries a comment saying it belongs to the sample and goes when the sample does

> Superseded the original AC-12, which required the example to be closed by default. The skeleton
> supplies no authentication scheme, so an inherited `[Authorize]` made the generated endpoint
> uncallable — it failed with a 500, because there is no scheme to challenge with. The shared base
> controller still carries `[Authorize]`; only the sample opts out.

### AC-13 (US-07) — cross-context

**Given** more than one module registered in the same service
**When** the migration pass runs
**Then** the platform tables migrate before every module, and each module's migration history is
tracked in its own schema, so that no module's migration depends on another module having been
applied first

### AC-14 (US-08) — happy path

**Given** a generated module
**When** the module author opens the module on its own rather than the whole solution
**Then** they get that module, the shared code it depends on and the module's own tests, and no
other module — so they can build it and run its tests. The host is excluded on purpose: it
references every module, so including it would transitively build them all and defeat the filter

### AC-15 (US-02) — happy path, one rule for where tests live

**Given** the repository after this work
**When** a module author looks for a module's tests
**Then** they find them inside that module's own folder, and the written conventions state that
rule plainly alongside the rule that the host's and the shared kernel's tests stay in the shared
test folder

### AC-16 (US-02) — error, the written conventions match the code

**Given** the documents that describe how a module registers itself
**When** a module author reads them
**Then** they describe the contract the code actually uses, and no document still describes a
contract that was replaced

### AC-17 (US-07) — happy path

**Given** the generator is complete
**When** the first real module of this repository is added
**Then** it is produced by the generator and not written by hand, and any place where the
generator's output had to be corrected is fixed in the generator as well

## 6. Non-functional requirements

| Aspect | Target | Measurement |
|---|---|---|
| Time to generate a module | ≤ 30 s excluding package restore | the elapsed time the command reports when it finishes, taken on the generate-and-build job's runner |
| Time from empty checkout to a building module | ≤ 5 min including restore and build | duration of the generate-and-build job on a cold runner |
| Generated module build cleanliness | 0 warnings and 0 formatting differences | the build and formatting steps of the automated build |
| Added duration of the automated build | ≤ 5 min for the generate-and-build job | job duration in the build history |
| Wiring completeness | 100% of generated modules are discovered and routed at startup | the generate-and-build job asserts the module is registered |
| Operating systems the generator runs on | Linux, macOS and Windows — the last through Git Bash or WSL, since the wrapper is a shell script | the generate-and-build job covers Linux and the generator-windows job covers Windows. No job covers macOS since 2026-12-23, because hosted macOS runners are often unavailable; it is checked by hand |

> The generate-and-build target was 3 minutes until 2026-11-29. The review of 2026-11-28 required
> that job to do strictly more — build the whole solution so a host that cannot compile with the
> generated module fails (G5), assert the host's dependency manifest lists it (G5), check the
> generated module's formatting, which this table already claimed (G10) — and the generator itself
> now creates the module's initial migration (S2), which restores packages and builds the host. The
> job measured 229 s after those landed. The target is now 5 minutes, which agrees with the
> cold-runner row above rather than contradicting it.
>
> The generator's own 30-second target is unchanged, and on 2026-11-30 what the figure contains
> changed again: the generator stopped creating the module's initial migration, which was the only
> step that restored packages and built the host. It now reports one elapsed figure with nothing
> excluded from it, because there is no longer anything to exclude.

> **What runs where.** The generator shells out only to tools present on all three platforms —
> `basename`, `cat`, `cp`, `dirname`, `find`, `grep`, `mkdir`, `mktemp`, `rm`, `rmdir`, `sed`,
> `sort`, `touch`, `tr` and `dotnet` — so it needs a shell and the .NET SDK and nothing else. On Windows that shell
> is Git Bash or WSL; the wrapper is not a PowerShell script, and making it one, or replacing it
> with a `dotnet tool`, is a roadmap decision rather than part of this feature.
>
> The verification scripts under `.template/module/verify/` are a different matter: they use
> `rsync`, `realpath`, `python3` and `chmod` semantics that Git Bash does not reproduce, and they are the
> developer's and the automated build's checks rather than the generator's interface. They require
> a POSIX environment — Linux, macOS, or WSL on Windows. A case that cannot hold in the
> environment running it reports that it was skipped rather than failing.

## 6.1 Security / privacy

- **Data classification:** internal. The generator reads and writes source files in a developer's
  own checkout and handles no runtime data.
- **Personal data touched:** none. The generated example uses invented domain data and stores no
  personal field.
- **AuthZ/AuthN impact:** no new runtime boundary, and this feature adds neither an
  authentication scheme nor a policy — the skeleton deliberately has none, and a deployment
  supplies its own. The generated example is built on the shared base controller, which requires
  an authenticated caller, and the example is the one deliberate opt-out: it carries
  `[AllowAnonymous]` so a freshly generated module is callable before a scheme exists. The
  attribute sits on the sample, carries a comment saying so, and is deleted with it; a real
  endpoint inherits the closed default. See AC-12. The generator itself has no runtime presence.
- **Abuse cases:**
  - A module name crafted to escape the module folder and write elsewhere in the filesystem: the
    generator accepts only a single capitalised word and refuses anything else before writing.
  - A generated example copied into production as-is, carrying a demonstration operation into a
    real deployment: the example is plainly marked as a sample to delete, and the first real
    module replaces rather than extends it.
  - The project-creation tooling runs scripts supplied by a template; a template obtained from
    somewhere other than this repository could run anything: the generator installs only the
    template that lives in this repository, and the automated build generates from that same copy.
  - A generated module whose boundary tests are deleted along with the example: the shared
    boundary tests scan every module present, so removing a module's own tests does not remove the
    rules.
- **Security review:** N/A — no new authorization boundary, no personal data, no new network
  surface. The generated example adds one operation that is open by design, marked as a sample and
  deleted with it; everything built on the shared base controller inherits the closed default.

## 7. Metrics / KPIs

- **Share of new modules created by the generator** — baseline: 0 (no generator, no modules),
  target: every module added in the 90 days after it ships.
- **Time from deciding to add a module to a module that builds** — baseline: measured once by
  hand before the generator exists, target: ≤ 5 minutes.
- **Generator breakages found by the automated build rather than by a developer** — baseline: 0 of
  0, target: 100% of breakages, counted over the first 6 months.
- **Boundary violations reaching the main branch** — baseline: unmeasurable today, since no test
  enforces the module rules, target: 0 once modules carry their own boundary tests.

## 8. Open questions

- [x] Where is the line between this feature and the roadmap's Orders step? Settled: the
  generator produces the Orders module and proves it builds, boots and migrates; the Orders
  aggregate, its domain events and its real endpoints stay in the Orders step, as US-07 and AC-17
  record. — owner: Eugene Potashkin, closed during `sdd:specify`
- [x] Does the repository layout change in this feature? Settled: nothing existing moves. A module
  keeps its tests in its own folder, the host's and the shared kernel's stay where they are, and
  the rule is written down so the repository states which applies where; §1 and AC-15 record it.
  — owner: Eugene Potashkin, closed during `sdd:design`
- [ ] Do the template's own sources belong in the solution, so they are built and formatted like
  every other file? Default now: no — they are excluded, and the generate-and-build job is what
  exercises them. — owner: Tech Lead, due: `sdd:design`
- [ ] Does the generated example stay in a module once the author has written real code, or is
  deleting it part of the author's first task? Default now: deleting it is part of the author's
  first task, and the generated module says so. — owner: Eugene Potashkin, due: before `sdd:tasks`
- [ ] The skeleton today has no module at all, and AC-10 makes a module-less host refuse to serve
  traffic, while the existing smoke test boots one. The migration pass is already exempt. Default
  now: the refusal stands and the smoke test opts out explicitly, so the opt-out is visible in
  exactly one place. — owner: Tech Lead, due: `sdd:design`
- [ ] Reversing the explicit-registration decision changes `AGENTS.md`, the architecture map and
  the module registry's own documented rationale, and the architecture map additionally describes
  a third contract that was never built. Correcting them is in scope here, as AC-16 records; what
  `design` still owns is the architecture decision record itself. — owner: Tech Lead, due:
  `sdd:design`
