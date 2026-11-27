---
id: T6
title: "Write the template's module skeleton — the five projects and their tests"
layer: "app"
deps: ["T2"]
blocks: ["T7", "T8"]
acs: []
files_hint: [".template/module/content/"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---

# T6 — Write the template's module skeleton — the five projects and their tests

## Place in the sequence

- **Blocked by:** T2 — Replace the module contract with an instance interface and a base class · **Blocks:** T7 — Write the template's example vertical slice, T8 — Write the template manifest and its symbols · **Wave:** 3 — parallel with T5; needs the contract shape from T2.
- **Lane:** shares `.template/module/` with T7 and T8 — serialized.

## Why (user story)

> No user story is delivered directly by this task; it is groundwork other tasks depend on.
>
> — `tasks §6, dependency graph`

Produces the files the template writes: the layer projects, their references, and the module's registration.

## Inlined context

> Layered per module, as the skeleton already is: domain, application, infrastructure, presentation, plus a contracts project holding what other modules may use. The generator adds no layer and no pattern.
>
> — `sad.md §5, verbatim` · full text: [sad.md](../sad.md)

> The template only ever writes new files. Every change to a file that already exists is made by the wrapper.
>
> — `sad.md §4, choice 4, abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** `TreatWarningsAsErrors` and `EnforceCodeStyleInBuild` are on, so generated code must satisfy `.editorconfig` and `dotnet format --verify-no-changes` or it fails the build.
>
> — `sad.md §2 Technical, verbatim` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes in this task; the example entity arrives in T7.

## API contract

Internal — no API surface.

## Acceptance criteria

No acceptance criterion is satisfied directly by this task. It is groundwork; the criteria it enables are listed on the tasks that depend on it.

## Checklist

- [ ] Create the five project files with the references the layers require — `.template/module/content/src/Modules/ModuleName/`
- [ ] Write the module class deriving from `ModuleBase`, carrying the attribute and its registrations
- [ ] Write a `DependencyInjection.cs` per layer: `AddApi`, `AddApplication`, `AddInfrastructure`
- [ ] Have `AddInfrastructure` call `AddModuleDataAccess` and `AddMigrationTarget` so the author never writes them
- [ ] Create the three test projects with the repository's test packages

## Edge cases

| Case | Behaviour |
|---|---|
| A module name that is also a C# keyword | Rejected by the wrapper's name rule in T9, not here |
| The template's files are not valid C# because of the tokens | Expected; they are excluded from the solution and proved by the CI job in T13 |

## Definition of Done

- [ ] Generating by hand from the template content produces projects that build once tokens are substituted
- [ ] Every generated project satisfies `.editorconfig`
- [ ] The module class needs no member the base class could have supplied
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
