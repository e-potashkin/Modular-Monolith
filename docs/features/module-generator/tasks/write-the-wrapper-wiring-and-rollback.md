---
id: T10
title: "Write the wrapper's wiring, verification and rollback"
layer: "app"
deps: ["T9"]
blocks: ["T11"]
acs: ["AC-01", "AC-07", "AC-08"]
files_hint: [".template/module/create-module.sh"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---

# T10 — Write the wrapper's wiring, verification and rollback

## Place in the sequence

- **Blocked by:** T9 — Write the wrapper's validation, collision check and generation · **Blocks:** T11 — Emit a solution filter for each generated module · **Wave:** 6 — needs generation from T9.
- **Lane:** shares the wrapper script with T9 and T11 — serialized.

## Why (user story)

> **As a** module author
> **I want** one command to produce a new module that already builds and runs
> **So that** I spend my first hour on the domain instead of on plumbing
>
> — `spec.md §4, US-01, verbatim` · full text: [spec.md](../spec.md)

Makes the two changes to existing files, proves each took effect, and undoes everything when one does not.

## Inlined context

> Every change to a file that already exists is made by the wrapper through `dotnet sln add` and `dotnet add reference`, each verified and each undone on failure.
>
> — `sad.md §4, choice 4, verbatim` · full text: [sad.md](../sad.md)

> The wrapper verifies each change it makes to an existing file, and on failure undoes those changes and deletes everything it created — the module folder and the solution filter.
>
> — `sad.md §8, Rollback, verbatim` · full text: [sad.md](../sad.md)

> **Hard rule:** The rollback removes only the module folder it created and the changes it recorded making; it never deletes by pattern.
>
> — `sad.md §11, verbatim` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

- Exit `0` prints every file created, every existing file changed, and the elapsed time; exit `4` reports the change that did not take and states the checkout was restored.

— `contracts/cli.md §Exit codes, §Output on success, abridged` · full text: [cli.md](../contracts/cli.md)

## Acceptance criteria

### AC-01 — happy path

> **Given** a module author working in a clean checkout of the skeleton, where no module of that
> name exists
> **When** they run the generator with a valid module name
> **Then** the generator creates the module, connects it to the running service, and the solution
> builds and its tests pass with no further edit by the author
>
> — `spec.md §5, AC-01, verbatim` · full text: [spec.md](../spec.md)

### AC-07 — error, a wiring edit that did not take

> **Given** a generation in which adding the module to the solution, or making the host depend on
> it, does not take effect, after the module's own files have already been written
> **When** the generator checks its own work before finishing
> **Then** it reports which change did not take effect, undoes everything it did — the module folder
> and any change that did take — so the checkout is as it was, and does not report success
>
> — `spec.md §5, AC-07, verbatim` · full text: [spec.md](../spec.md)

### AC-08 — happy path, the author is told what changed

> **Given** a successful generation
> **When** the generator finishes
> **Then** it lists every file it created, every existing file it changed, and how long it took
>
> — `spec.md §5, AC-08, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add the module's projects to the solution with `dotnet sln add --solution-folder`
- [ ] Add the host's dependency on the module with `dotnet add reference`
- [ ] Read each change back and confirm it took effect
- [ ] Record every change made and every file created, so the rollback is a list rather than a pattern
- [ ] On any unverified change, undo the recorded changes, delete the created files, and exit 4
- [ ] On success, print the created and changed files and the elapsed time

## Edge cases

| Case | Behaviour |
|---|---|
| A change reports success but does not appear on read-back | Treated as failure: roll back and exit 4 |
| The rollback itself fails | Report what could not be undone, naming each file; never claim success |
| Adding a project rewrites an empty solution folder element as self-closing | Cosmetic churn in the solution file; not a failure |

## Definition of Done

- [ ] A test simulates a wiring change that does not take and asserts the working tree is restored
- [ ] A successful run lists every created and changed file and the elapsed time
- [ ] Elapsed time is under 30 s excluding restore, on the CI runner
- [ ] lint clean
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
