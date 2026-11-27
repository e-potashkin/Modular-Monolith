---
id: T11
title: "Emit a solution filter for each generated module"
layer: "app"
deps: ["T10"]
blocks: ["T13"]
acs: ["AC-14"]
files_hint: [".template/module/create-module.sh", "solution-filters/"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "todo"
step: ""
---

# T11 — Emit a solution filter for each generated module

## Place in the sequence

- **Blocked by:** T10 — Write the wrapper's wiring, verification and rollback · **Blocks:** T13 — Add the generate-and-build job to continuous integration · **Wave:** 7 — needs the wiring and rollback from T10.
- **Lane:** shares the wrapper script with T10 — serialized.

## Why (user story)

> **As a** module author
> **I want** each module to come with a way to open and build just that module and the shared code
> **So that** a growing module count does not slow down every build I run
>
> — `spec.md §4, US-08, verbatim` · full text: [spec.md](../spec.md)

Gives the author a way to open one module instead of every module, and makes the filter part of what the rollback undoes.

## Inlined context

> Each generated module brings a solution filter holding that module, the shared kernel, the host and the module's own tests, so a developer can open one module rather than every module.
>
> — `sad.md §4, choice 3, verbatim` · full text: [sad.md](../sad.md)

> A run also creates two things outside the module folder that nothing else owns: the module's entry in the solution, and its solution filter. Created files are recorded and removed by the rollback.
>
> — `sad.md §4, choice 3, verbatim` · full text: [sad.md](../sad.md)

> **Hard rule:** The filter is a created file, so it is in the rollback's recorded list and in the collision check.
>
> — `sad.md §11 + §8, abridged` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-14 — happy path

> **Given** a generated module
> **When** the module author opens the module on its own rather than the whole solution
> **Then** they get that module, the shared code it depends on, the host and the module's own tests,
> and no other module — so they can build it, run its tests and start the service from it
>
> — `spec.md §5, AC-14, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Write `solution-filters/<Module>.slnf` holding the module's projects, the shared kernel, the host and the module's tests
- [ ] Add the filter to the created-file list so the rollback removes it
- [ ] Add the filter path to the success output

## Edge cases

| Case | Behaviour |
|---|---|
| A filter already exists for that name | Caught by the collision check in T9 before anything is written |
| A run that rolls back | The filter is deleted with everything else created |

## Definition of Done

- [ ] Opening the generated filter builds the module and runs its tests
- [ ] The filter excludes every other module
- [ ] A rolled-back run leaves no filter behind
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
