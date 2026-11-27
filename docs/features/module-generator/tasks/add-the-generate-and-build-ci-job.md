---
id: T13
title: "Add the generate-and-build job to continuous integration"
layer: "tests"
deps: ["T11", "T12"]
blocks: ["T15"]
acs: ["AC-09"]
files_hint: [".github/workflows/ci.yml"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "todo"
step: ""
---

# T13 — Add the generate-and-build job to continuous integration

## Place in the sequence

- **Blocked by:** T11 — Emit a solution filter for each generated module, T12 — Produce the generated module's initial migration · **Blocks:** T15 — Produce the Orders module with the generator · **Wave:** 8 — needs a generator that completes, from T11, and a migration from T12.
- **Lane:** own lane.

## Why (user story)

> **As a** skeleton maintainer
> **I want** the automated build to generate a throwaway module and prove it still builds and runs
> **So that** my change to the shared code breaks the generator in my own change, not months later
>
> — `spec.md §4, US-05, verbatim` · full text: [spec.md](../spec.md)

Makes the template break the build that broke it, instead of months later.

## Inlined context

> The build generates a throwaway module into a scratch copy of the repository, leaving the tracked files untouched, builds it and runs the suites that need no external dependency.
>
> — `sad.md §6, flow 3, verbatim` · full text: [sad.md](../sad.md)

> Added duration of the automated build: ≤ 3 min for the generate-and-build job, measured by job duration in the build history.
>
> — `sad.md §10, QG-2, verbatim` · full text: [sad.md](../sad.md)

> **Hard rule:** The template's sources are excluded from the solution, so nothing compiles or formats them. Drift is caught only by this job.
>
> — `sad.md §11, verbatim` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes — the job starts no database container, by decision.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-09 — cross-context

> **Given** a skeleton maintainer who changes the shared code a generated module depends on
> **When** the automated build runs on their change
> **Then** the build generates a throwaway module into a scratch copy of the repository, leaving the
> tracked files untouched, builds it and runs the suites that need no external dependency, and fails
> that change if the generated module does not build or those suites do not pass
>
> — `spec.md §5, AC-09, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add a job that copies the repository to a scratch location
- [ ] Generate a throwaway module into the copy and build it
- [ ] Run the suites that need no external dependency
- [ ] Fail the change when the module does not build or a suite fails
- [ ] Keep the job inside three minutes

## Edge cases

| Case | Behaviour |
|---|---|
| The tracked tree | Never written to; the job works in a copy |
| A suite needing a database | Not run in this job; covered by the normal test run |
| The job exceeding three minutes | A budget breach worth investigating, not a silent slowdown |

## Definition of Done

- [ ] The job fails when the shared kernel changes in a way that breaks the template
- [ ] The tracked working tree is unmodified after the job
- [ ] The job completes inside three minutes
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
