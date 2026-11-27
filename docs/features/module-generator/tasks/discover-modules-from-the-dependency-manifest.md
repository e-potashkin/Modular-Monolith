---
id: T3
title: "Discover modules from the dependency manifest"
layer: "wiring"
deps: ["T2"]
blocks: ["T4"]
acs: ["AC-11"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/", "src/Host/ModularMonolith.Host/Program.cs", "Directory.Packages.props"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---

# T3 — Discover modules from the dependency manifest

## Place in the sequence

- **Blocked by:** T2 — Replace the module contract with an instance interface and a base class · **Blocks:** T4 — Refuse to serve traffic without a module, and exempt the migration pass · **Wave:** 3 — needs the instance contract from T2.
- **Lane:** shares `src/Host/` with T4 — serialized.

## Why (user story)

> **As a** module author
> **I want** one command to produce a new module that already builds and runs
> **So that** I spend my first hour on the domain instead of on plumbing
>
> — `spec.md §4, US-01, verbatim` · full text: [spec.md](../spec.md)

Removes the hand-maintained module array, which is the edit a generator would otherwise have to make as text.

## Inlined context

> The host finds its modules at startup among the dependencies it declares, read from the dependency manifest the build emits rather than from the host assembly's own reference list — a project reference whose types the host never uses is absent from that list, so reading it would miss a correctly wired module.
>
> — `sad.md §1 ¶ composition, verbatim` · full text: [sad.md](../sad.md)

> A probe built a host with a project reference to a module whose types the host never uses: the entry assembly's reference list missed it, loaded assemblies missed it, the dependency manifest found it.
>
> — `adr/0002 §Decision outcome, abridged` · full text: [0002-discover-modules-from-the-dependency-manifest.md](../adr/0002-discover-modules-from-the-dependency-manifest.md)

> **Hard rule:** Discovery now depends on the naming convention `*.Modules.*`. A module project named outside it is invisible.
>
> — `adr/0002 §Consequences, verbatim` · full text: [0002-discover-modules-from-the-dependency-manifest.md](../adr/0002-discover-modules-from-the-dependency-manifest.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-11 — happy path, no list to maintain

> **Given** a module author who has generated a module and made the host depend on it
> **When** the service starts
> **Then** the module is found and its operations answer, without the author having added it to any
> list of modules kept by hand
>
> — `spec.md §5, AC-11, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add the dependency-manifest package to `Directory.Packages.props` and reference it from the shared kernel
- [ ] Read the manifest's runtime libraries, keep those of type `project` whose name matches the module convention, and load them — `src/SharedKernel/…Api/Modules/`
- [ ] Find the `IModule` implementations in those assemblies and construct each one
- [ ] Delete the `moduleAssemblies` array from `Program.cs` and the explicit pass-through
- [ ] Surface a load failure as a thrown error, never a console warning

## Edge cases

| Case | Behaviour |
|---|---|
| A referenced module whose types the host never uses | Still discovered — this is the case the probe showed other mechanisms miss |
| An assembly that matches the name convention but holds no module | Contributes nothing; it is not an error on its own |
| An assembly that cannot be loaded | Throws, naming the assembly — never swallowed |

## Definition of Done

- [ ] A test asserts a referenced-but-unused module project is discovered
- [ ] A test asserts a load failure throws rather than being logged and skipped
- [ ] `Program.cs` holds no module list
- [ ] lint + vet clean
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
