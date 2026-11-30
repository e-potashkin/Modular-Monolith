---
id: T16
title: "Remove every sample marker and verify none remains"
layer: "docs"
deps: ["T11", "T15"]
blocks: []
acs: ["AC-12"]
files_hint: ["src/Modules/Orders", "shared/ModularMonolith.Contracts/Orders", "AGENTS.md"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "M"
status: "done"
step: "COMMIT"
---
# T16 — Remove every sample marker and verify none remains

## Place in the sequence

- **Blocked by:** T11 — the last module file to be rewritten · T15 — the parity check must already point elsewhere · **Blocks:** nothing · **Wave:** 7, the closing task.
- **Lane:** own lane. It sweeps files every earlier task touched, so it runs last.

## Why (user story)

> **As a** module author
> **I want** the Orders module to answer, in code, the questions `AGENTS.md` answers in prose
> **So that** I copy a pattern the repository's own rules endorse instead of the sample's
> known-wrong one
>
> — `spec.md §4, US-05, verbatim` · full text: [spec.md](../spec.md)

This task is the feature's blunt measure: zero files under `src/` and `shared/` still headed with the sample marker, and the five conventions each demonstrably worked through.

## Inlined context

> **Files carrying the sample marker** — baseline: 18 files under `src/` and `shared/` are headed `// SAMPLE: delete this file`. Target: **0** when this feature merges. This is the blunt measure of whether the sample was replaced or merely added to.
>
> — `spec.md §7, metrics, verbatim` · full text: [spec.md](../spec.md)

> **Conventions with a worked instance in the Orders module** — baseline: 0 of the five — a guard predicate reached by a handler, an aggregate owning a child collection, a retry-safe command, a transition safe under concurrency, and a domain event that reaches a handler. Target: **5 of 5**.
>
> — `spec.md §7, metrics, verbatim` · full text: [spec.md](../spec.md)

> Four of the five are worked through in the Orders module itself. The fifth — a domain event reaching a handler — is worked through in the **shared kernel**, because §1 holds the Orders module to registering no handler for its own events.
>
> — `spec.md §5, AC-12 rationale, verbatim` · full text: [spec.md](../spec.md)

> **Hard rule:** The marker stays where it belongs — in `.template/module/content/`, because the generator's job is to emit a sample a module author then deletes. **Do not sweep the template.**
>
> — `spec.md §2 and §5, abridged` · full text: [spec.md](../spec.md)

> **Hard rule:** This repository carries no employer, vendor, product or internal-path names, in code, comments, commits or documents. Check before committing.
>
> — `.claude/rules/security.md, verbatim`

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

- [ ] **The marker goes, `[AllowAnonymous]` stays.** AC-10 keeps the attribute on every Orders endpoint; only the `// SAMPLE` comment is swept
- [ ] Grep `src/` and `shared/` for `SAMPLE: delete this file` and remove every remaining one, rewriting the comment that file actually needs
- [ ] Confirm `.template/module/content/` still carries its markers — they belong there
- [ ] Walk the five conventions and name, in `AGENTS.md` or the module's own comments, where each is worked through
- [ ] Add a check that fails the build if a marker reappears under `src/` or `shared/`
- [ ] Confirm no employer, vendor or internal-path name entered the tree

## Edge cases

| Case | Behaviour |
|---|---|
| A file keeps `[AllowAnonymous]` after the sweep | Correct, and required. AC-10 makes it a deliberate decision rather than sample residue |
| A marker remains in `.template/module/content/` | Correct. The generator emits a sample; the marker is the instruction to delete it |
| A file keeps its marker because nothing replaced it | That file is leftover sample. Delete the file, not just the comment |
| A new module is generated after this feature | It arrives with markers, as it should, and its author deletes them |
| The count is 0 but a convention is unworked | The metric passes and AC-12 does not. Both are checked — the marker count is the blunt measure, the five conventions the real one |

## Definition of Done

- [ ] `grep -r "SAMPLE: delete this file" src/ shared/` returns nothing
- [ ] The same grep over `.template/module/content/` still returns its files
- [ ] A build check fails if a marker reappears under `src/` or `shared/`
- [ ] All five conventions have a named worked instance, four in the module and one in the shared kernel
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
