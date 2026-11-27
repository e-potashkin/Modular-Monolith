---
id: T12
title: "Produce the generated module's initial migration"
layer: "migration"
deps: ["T7"]
blocks: ["T13"]
acs: ["AC-13"]
files_hint: [".template/module/content/", ".template/module/create-module.sh"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "todo"
step: ""
---

# T12 — Produce the generated module's initial migration

## Place in the sequence

- **Blocked by:** T7 — Write the template's example vertical slice · **Blocks:** T13 — Add the generate-and-build job to continuous integration · **Wave:** 5 — needs the example entity from T7.
- **Lane:** migration layer — serialized by the engine.

## Why (user story)

> **As a** skeleton maintainer
> **I want** the first real module of this repository to be produced by the generator
> **So that** the template mirrors a module that genuinely exists, as the roadmap requires
>
> — `spec.md §4, US-07, verbatim` · full text: [spec.md](../spec.md)

Makes a generated module migrate on first run, so the example's row has somewhere to go.

## Inlined context

> This repository generates migrations with EF Core: a C# `Migration` class, a `.Designer.cs`, and a model snapshot that must stay consistent with both. The DDL in the data model is a review reference, not a file to promote.
>
> — `data-model.md §intro, abridged` · full text: [data-model.md](../data-model.md)

> Platform tables at 0, every module at a shared default; order between modules is immaterial because no module's migration depends on another's.
>
> — `sad.md §8, Migration order, verbatim` · full text: [sad.md](../sad.md)

> **Hard rule:** Migrations must be backward compatible. Expand first, contract in a later release.
>
> — `CLAUDE.md §Conventions, abridged` · full text: [CLAUDE.md](../../../CLAUDE.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

The staged design is `data-model.md` §Expected DDL. **No `.up.sql` / `.down.sql` pair is promoted** — EF Core generates the migration from the entity configuration, and a hand-written pair would desynchronise the model snapshot.

— `_audit/data-model-2026-11-27.md §Staged migrations, abridged` · full text: [audit](../_audit/data-model-2026-11-27.md)

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-13 — cross-context

> **Given** more than one module registered in the same service
> **When** the migration pass runs
> **Then** the platform tables migrate before every module, and each module's migration history is
> tracked in its own schema, so that no module's migration depends on another module having been
> applied first
>
> — `spec.md §5, AC-13, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Run the documented `dotnet ef migrations add` command against a generated module
- [ ] Compare the emitted `Up` against the expected DDL in the data model
- [ ] Decide and document whether the generator runs this command itself or the author does
- [ ] Confirm the history table lands in the module's own schema under EF Core's default name

## Edge cases

| Case | Behaviour |
|---|---|
| The emitted `Up` differs from the expected DDL | The entity configuration does not say what the design says; fix the configuration, not the migration |
| A module generated before the tool runs | Has no migration; the migration pass applies nothing for it |

## Definition of Done

- [ ] A generated module's migration applies and reverts cleanly against a container
- [ ] Its history table is in its own schema under EF Core's default name
- [ ] The platform tables migrate before the module
- [ ] The emitted DDL matches the data model's expectation
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
