---
id: T2
title: "Replace the module contract with an instance interface and a base class"
layer: "wiring"
deps: ["T1"]
blocks: ["T3", "T5", "T6"]
acs: []
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---

# T2 — Replace the module contract with an instance interface and a base class

## Place in the sequence

- **Blocked by:** T1 — Rename the host project and move its tests beside it · **Blocks:** T3 — Discover modules from the dependency manifest, T5 — Add the module boundary rules and the wiring-completeness rule, T6 — Write the template's module skeleton — the five projects and their tests · **Wave:** 2 — everything about modules is written against this contract.
- **Lane:** compile-coupled: the interface, the descriptor and the registry change together, because the registry cannot compile against the old interface once it changes.

## Why (user story)

> No user story is delivered directly by this task; it is groundwork other tasks depend on.
>
> — `tasks §6, dependency graph`

Puts the contract and its defaults in place so a generated module can be short.

## Inlined context

> A module is an instance implementing the module contract, with a base class supplying defaults, so a module declares only what differs from the default.
>
> — `sad.md §1 ¶ composition, abridged` · full text: [sad.md](../sad.md)

> **Chosen:** Option 3. It is the only option that can carry defaults, and defaults are what make a generated module short enough to read. The contract gains no pipeline hook in this pass.
>
> — `adr/0001 §Decision outcome, abridged` · full text: [0001-instance-module-contract-with-a-base-class.md](../adr/0001-instance-module-contract-with-a-base-class.md)

> The base class derives the module's schema from its name, lower-cased so it matches the platform schema's own spelling, and gives every module the same default migration order.
>
> — `sad.md §1 ¶ composition, abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** A module type must have a parameterless constructor, which the host relies on and nothing enforces at compile time.
>
> — `adr/0001 §Consequences, verbatim` · full text: [0001-instance-module-contract-with-a-base-class.md](../adr/0001-instance-module-contract-with-a-base-class.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes. The schema *name* becomes a derived property on the base class; no table is touched.

## API contract

Internal — no API surface.

## Acceptance criteria

No acceptance criterion is satisfied directly by this task. It is groundwork; the criteria it enables are listed on the tasks that depend on it.

## Checklist

- [ ] Replace `IModule`'s static abstract members with instance members: `Name`, `RegisterServices` — `src/SharedKernel/…Api/Modules/IModule.cs`
- [ ] Add `ModuleBase` with the defaults: `Name` from the type name, `Schema` as the name lower-cased, `PresentationAssembly` from the type's assembly, `MigrationOrder` — same folder
- [ ] Add the `[Module("Name", Description = …)]` attribute the base class reads for the name
- [ ] Delete `ModuleDescriptor`; reflection over static members is no longer needed
- [ ] Rewrite `ModuleRegistry` to register each discovered module as a singleton `IModule` instead of keeping a static list

## Edge cases

| Case | Behaviour |
|---|---|
| Two hosts booted in one test process | Each gets its own registrations; the static list that previously leaked between them is gone |
| A module class that is not public | It is not discovered; T3 covers how that surfaces |

## Definition of Done

- [ ] The solution builds; `ModuleRegistry` no longer holds static mutable state
- [ ] A unit test boots two service collections in one process and each sees only its own modules
- [ ] `ModuleBase` derives the schema as the lower-cased name, covered by a unit test
- [ ] lint + vet clean
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
