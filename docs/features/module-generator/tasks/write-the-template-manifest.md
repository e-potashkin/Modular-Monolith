---
id: T8
title: "Write the template manifest and its symbols"
layer: "app"
deps: ["T6"]
blocks: ["T9"]
acs: []
files_hint: [".template/module/.template.config/template.json"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "todo"
step: ""
---

# T8 — Write the template manifest and its symbols

## Place in the sequence

- **Blocked by:** T6 — Write the template's module skeleton — the five projects and their tests · **Blocks:** T9 — Write the wrapper's validation, collision check and generation · **Wave:** 4 — needs the content from T6 to know what to substitute.
- **Lane:** shares `.template/module/` with T6 and T7 — serialized.

## Why (user story)

> No user story is delivered directly by this task; it is groundwork other tasks depend on.
>
> — `tasks §6, dependency graph`

Makes the content instantiable: the name substitution, the entity-name derivation and its override.

## Inlined context

> The generator derives the entity name from the module name and lets the author override it when the derivation reads badly.
>
> — `sad.md §11, abridged` · full text: [sad.md](../sad.md)

> The template engine's post actions cannot edit arbitrary files, cannot undo themselves, and its add-to-solution action does not handle `.slnx` reliably.
>
> — `sad.md §4, choice 4, verbatim` · full text: [sad.md](../sad.md)

> **Hard rule:** Substitution is text matching, not semantic: pick a token that cannot appear by accident, and avoid a dash in it.
>
> — `api-sync-report / research findings, abridged` · full text: [api-sync-report.md](../contracts/api-sync-report.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

No acceptance criterion is satisfied directly by this task. It is groundwork; the criteria it enables are listed on the tasks that depend on it.

## Checklist

- [ ] Declare the `Name` symbol with its file-rename and replacement token
- [ ] Declare the derived entity symbol — the name with a trailing `s` removed — and the `--entity` parameter that overrides it
- [ ] Declare no post actions; the wrapper performs every change to an existing file
- [ ] Exclude the template's own scripts and documents from the generated output

## Edge cases

| Case | Behaviour |
|---|---|
| A module name containing the token by accident | Avoided by choosing a token that cannot occur in a module name |
| `--entity` not supplied | The derived value is used |

## Definition of Done

- [ ] `dotnet new` instantiates the template into a scratch directory
- [ ] The entity name is derived by default and overridden when the option is passed
- [ ] No post action runs
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
