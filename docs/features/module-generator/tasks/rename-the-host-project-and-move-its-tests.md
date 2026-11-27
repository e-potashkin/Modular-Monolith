---
id: T1
title: "Rename the host project and move its tests beside it"
layer: "wiring"
deps: []
blocks: ["T2"]
acs: ["AC-15"]
files_hint: ["ModularMonolith.slnx", "src/Host/", "tests/ModularMonolith.Host.Tests/", ".github/workflows/ci.yml", "CLAUDE.md"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "todo"
step: ""
---

# T1 — Rename the host project and move its tests beside it

## Place in the sequence

- **Blocked by:** nothing · **Blocks:** T2 — Replace the module contract with an instance interface and a base class · **Wave:** 1 — first, because the template encodes these paths and changing them afterwards breaks it.
- **Lane:** own lane, but it moves files every later task references.

## Why (user story)

> **As a** module author
> **I want** the generated module to arrive with a working example reaching every layer, and with
> the boundary rules already checked by tests
> **So that** I copy a correct pattern rather than reconstructing one from prose
>
> — `spec.md §4, US-02, verbatim` · full text: [spec.md](../spec.md)

Puts the repository in the layout the template will encode, before a single template file is written.

## Inlined context

> The host project is renamed `ModularMonolith.Api` for the surface it exposes while its folder keeps its name, its tests move beside it, and each generated module brings a solution filter.
>
> — `sad.md §4, choice 3, abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** The `--startup-project` path in CLAUDE.md's `dotnet ef migrations add` snippet stays `src/Host/ModularMonolith.Host` but the project file inside it is different, and must be updated in the same change.
>
> — `_audit/data-model-2026-11-27.md §Promote-time hint, verbatim` · full text: [data-model-2026-11-27.md](../_audit/data-model-2026-11-27.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-15 — happy path, one rule for where tests live

> **Given** the repository after this work
> **When** a module author looks for the tests of the host, or of any module
> **Then** they find them beside what they test, and the shared test folder holds only the suites
> that span more than one project — the boundary suite and the shared kernel's own tests
>
> — `spec.md §5, AC-15, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Rename the project file to `ModularMonolith.Api.csproj`, folder unchanged — `src/Host/ModularMonolith.Host/`
- [ ] Update the assembly and root namespace so they match the new project name
- [ ] Move `tests/ModularMonolith.Host.Tests/` to `src/Host/`, beside the host
- [ ] Update every `<ProjectReference>` that pointed at the old project file
- [ ] Update `ModularMonolith.slnx` — both the renamed project and the moved test project
- [ ] Update the build, test and migrate commands in `CLAUDE.md`, including `--startup-project`
- [ ] Check `.github/workflows/ci.yml` still resolves every path it names

## Edge cases

| Case | Behaviour |
|---|---|
| `tests/` after the move | Holds only the suites spanning more than one project: the boundary suite and the shared kernel's tests |
| A stale reference to the old project name | The build fails; nothing is left pointing at a project file that no longer exists |

## Definition of Done

- [ ] The solution builds and every existing test passes
- [ ] `dotnet format --verify-no-changes` is clean
- [ ] `CLAUDE.md`'s commands all run as written
- [ ] No file outside `src/Host/` and the solution references the old project name
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
