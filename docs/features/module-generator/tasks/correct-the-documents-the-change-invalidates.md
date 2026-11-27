---
id: T13
title: "Correct the documents this change invalidates"
layer: "docs"
deps: ["T3"]
blocks: ["T14"]
acs: ["AC-16"]
files_hint: ["CLAUDE.md", "docs/architecture-map.md", "src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T13 — Correct the documents this change invalidates

## Place in the sequence

- **Blocked by:** T3 — Refuse to serve traffic without a module, and exempt the migration pass · **Blocks:** T14 — Produce the Orders module with the generator · **Wave:** 4.
- **Lane:** own lane.

## Why (user story)

> **As a** module author
> **I want** the generated module to arrive with a working example reaching every layer, and with
> the boundary rules already checked by tests
> **So that** I copy a correct pattern rather than reconstructing one from prose
>
> — `spec.md §4, US-02, verbatim` · full text: [spec.md](../spec.md)

Leaves one description of how a module registers itself, matching the code.

## Inlined context

> `CLAUDE.md`, the architecture map and the module registry's own documented rationale all state the previous rule and must be corrected in the same change.
>
> — `adr/0002 §Consequences, verbatim` · full text: [0002-discover-modules-from-the-dependency-manifest.md](../adr/0002-discover-modules-from-the-dependency-manifest.md)

> The architecture map's conventions section still describes an `Add<Module>Module` registration contract that was never built.
>
> — `sad.md §3 brownfield note, abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** `CLAUDE.md` says the skeleton has no authorization at all, which reads as a contradiction with the base controller's requirement; correcting that sentence is part of this task.
>
> — `sad.md §8, Authorization, verbatim` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-16 — error, the written conventions match the code

> **Given** the documents that describe how a module registers itself
> **When** a module author reads them
> **Then** they describe the contract the code actually uses, and no document still describes a
> contract that was replaced
>
> — `spec.md §5, AC-16, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Correct `CLAUDE.md`'s module-registration rule to describe discovery
- [ ] Correct `CLAUDE.md`'s authorization sentence so it does not contradict the base controller
- [ ] Correct the architecture map's conventions entry, which describes a contract that was never built
- [ ] Correct the module registry's own documentation comment
- [ ] State the test-location rule in `CLAUDE.md`: a module keeps its tests inside its own folder; the host's and the shared kernel's stay in the shared test folder

## Edge cases

| Case | Behaviour |
|---|---|
| The architecture map's `reflects_commit` | Left stale; regenerating the map is `survey`'s job, not this task's |
| A document describing the superseded contract | None may remain |

## Definition of Done

- [ ] No document describes the explicit module array or the `Add<Module>Module` contract
- [ ] `CLAUDE.md`'s authorization sentence matches what the base controller does
- [ ] Every command in `CLAUDE.md` runs as written
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
