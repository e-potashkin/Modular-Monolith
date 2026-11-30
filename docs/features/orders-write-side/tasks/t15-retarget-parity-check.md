---
id: T15
title: "Retarget the generator's parity check away from Orders"
layer: "docs"
deps: []
blocks: ["T16"]
acs: ["AC-12"]
files_hint: [".template/module/verify/verify-parity.sh", "AGENTS.md"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
---
# T15 — Retarget the generator's parity check away from Orders

## Place in the sequence

- **Blocked by:** nothing · **Blocks:** T16 — the sample-marker sweep · **Wave:** 1. It has no code dependency and can land first.
- **Lane:** own lane, outside `src/` entirely.

## Why (user story)

> **As a** module author
> **I want** the Orders module to answer, in code, the questions `AGENTS.md` answers in prose
> **So that** I copy a pattern the repository's own rules endorse instead of the sample's
> known-wrong one
>
> — `spec.md §4, US-05, verbatim` · full text: [spec.md](../spec.md)

This task removes the contradiction the feature creates: a check asserting Orders is still the generator's output, against a module this feature deliberately rewrites.

## Inlined context

> `.template/module/verify/verify-parity.sh` asserts that the Orders module is still the generator's output, by diffing the template against the tracked module. This feature makes that false by design. **Decision taken:** retarget the check at the throwaway module the automated build already generates on every run, and say in `AGENTS.md` that Orders is no longer the parity target.
>
> — `spec.md §8, open question 3, verbatim — resolved at the tasks stage` · full text: [spec.md](../spec.md)

> `verify-parity.sh` (the Orders module is still the generator's output) — one of eight scripts in `.template/module/verify/`. Each builds in a scratch copy of the repository and never writes the tracked tree.
>
> — `AGENTS.md, verification scripts, abridged`

> **Hard rule:** Each verification script builds in a **scratch copy** of the repository and never writes the tracked tree. Keep that property.
>
> — `AGENTS.md, verification scripts, verbatim`

> **Hard rule:** The marker remains in the generator's own template content, which is where it belongs: the generator exists to emit a sample that a module author deletes.
>
> — `spec.md §5, AC-12 rationale, verbatim` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-12 — US-05 — the module teaches the convention rather than breaking it

> **Given** a module author reading the Orders module after this feature ships
> **When** they look for the five conventions §7 counts — how a business rule is reached, what the
> order owns, what a retried placement does, how a transition stays safe when two callers race, and
> how a raised domain event reaches a handler
> **Then** they find each one worked through, and no file in the module — nor in the module's
> folder of the shared wire contract — still carries the marker that says it is a sample to be
> deleted
>
> — `spec.md §5, AC-12, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Point `verify-parity.sh` at a module it generates into a scratch copy, not at the tracked `src/Modules/Orders/` — `.template/module/verify/verify-parity.sh`
- [ ] Keep the scratch-copy property: the script still writes nothing in the tracked tree
- [ ] Record in `AGENTS.md` that Orders is no longer the parity target, and what is — `AGENTS.md`
- [ ] Run the whole verify suite and confirm all eight scripts pass

## Edge cases

| Case | Behaviour |
|---|---|
| The generator's template changes later | The check still compares template to freshly generated output, so it keeps working — which is why retargeting beats pinning a baseline |
| Someone reads `AGENTS.md` looking for the parity target | They find the new target named, not a stale sentence about Orders |
| The script is run on Windows | Unchanged — the verify scripts already need a POSIX environment, and `AGENTS.md` says so |

## Definition of Done

- [ ] `verify-parity.sh` passes against the Orders module as this feature leaves it
- [ ] It still fails when the generator's output genuinely diverges from its template, proved once by hand
- [ ] It writes nothing in the tracked tree
- [ ] `AGENTS.md` names the new parity target
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
