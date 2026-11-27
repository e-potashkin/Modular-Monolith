---
id: T15
title: "Produce the Orders module with the generator"
layer: "wiring"
deps: ["T5", "T13", "T14"]
blocks: []
acs: ["AC-17"]
files_hint: ["src/Modules/Orders/", "ModularMonolith.slnx", "src/Host/", "solution-filters/"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "todo"
step: ""
---

# T15 — Produce the Orders module with the generator

## Place in the sequence

- **Blocked by:** T5 — Add the module boundary rules and the wiring-completeness rule, T13 — Add the generate-and-build job to continuous integration, T14 — Correct the documents this change invalidates · **Blocks:** nothing · **Wave:** 9 — last; it is the proof the rest worked.
- **Lane:** own lane.

## Why (user story)

> **As a** skeleton maintainer
> **I want** the first real module of this repository to be produced by the generator
> **So that** the template mirrors a module that genuinely exists, as the roadmap requires
>
> — `spec.md §4, US-07, verbatim` · full text: [spec.md](../spec.md)

Validates the template against a real module, which is what the roadmap's dependency required.

## Inlined context

> Building the generator first means the first module is produced by it, which is the only honest test of whether the conventions can in fact be carried mechanically.
>
> — `spec.md §1 ¶2, verbatim` · full text: [spec.md](../spec.md)

> The generator produces the Orders module and proves it builds, boots and migrates; the Orders aggregate, its domain events and its real endpoints stay in the Orders step.
>
> — `spec.md §8, settled question, verbatim` · full text: [spec.md](../spec.md)

> **Hard rule:** Any place where the generator's output had to be corrected is fixed in the generator as well.
>
> — `spec.md §5, AC-17, verbatim` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

The Orders module's own schema and its initial migration, as produced by the generator. No hand-written schema.

## API contract

The generated example operation, as produced. The Orders domain's real endpoints belong to roadmap step 4.

## Acceptance criteria

### AC-17 — happy path

> **Given** the generator is complete
> **When** the first real module of this repository is added
> **Then** it is produced by the generator and not written by hand, and any place where the
> generator's output had to be corrected is fixed in the generator as well
>
> — `spec.md §5, AC-17, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Run the generator for `Orders`
- [ ] Confirm the solution builds and every test passes
- [ ] Confirm the host discovers it and the migration pass applies its schema
- [ ] Fix in the generator anything that had to be corrected by hand, then regenerate
- [ ] Commit the generated module

## Edge cases

| Case | Behaviour |
|---|---|
| The generated module needs a manual correction | The correction goes into the generator and the module is regenerated — never corrected only in place |
| The Orders domain | Out of scope here; this task produces the module, roadmap step 4 fills it |

## Definition of Done

- [ ] `src/Modules/Orders/` exists and was produced by the generator, not by hand
- [ ] The solution builds, every test passes, the boundary suite is no longer vacuous
- [ ] The host discovers Orders and its migration applies
- [ ] No correction was made to the module that was not also made to the generator
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
