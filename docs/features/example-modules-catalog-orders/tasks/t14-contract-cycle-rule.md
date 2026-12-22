---
id: T14
title: "Forbid cycles among module contract dependencies in the boundary suite"
layer: "tests"
deps: ["T3"]
blocks: []
acs: ["AC-17"]
files_hint: ["tests/ModularMonolith.ArchitectureTests/ModuleBoundaryRules.cs", "tests/ModularMonolith.ArchitectureTests/ModuleBoundaryTests.cs", "tests/ModularMonolith.ArchitectureTests/ModuleReferenceReadingTests.cs"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T14 — Forbid cycles among module contract dependencies in the boundary suite

## Place in the sequence

- **Blocked by:** T3 — Stop domain-event dispatch at the first failure and delete the follow-up machinery from the kernel · **Blocks:** nothing · **Wave:** 2 — after T3, which removes rule R7 from the same two files.
- **Lane:** shares `ModuleBoundaryRules.cs` and `ModuleBoundaryTests.cs` with T3 — serialized after it. It runs beside T4 and T10.

## Why (user story)

> **As a** skeleton maintainer
> **I want** the follow-up machinery removed and the event bus added
> **So that** the shared kernel, the generator's sample and the rule files describe one simple
> shape
>
> — `spec.md §4, US-09, verbatim` · full text: [spec.md](../spec.md)

This task makes the boundary suite check a boundary that is crossed, in one direction only.

## Inlined context

> Chosen: Full cycle check on the graph — one node per module, one arrow for each declared reference
> to another module's `Contracts` project, and a search for a cycle of any length. The rule reads
> declared project references, as the isolation rule does, and its message names the modules on the
> cycle.
>
> — `adr/0013-forbid-cycles-among-module-contract-dependencies.md, Decision outcome, abridged` · full text: [adr/0013-forbid-cycles-among-module-contract-dependencies.md](../adr/0013-forbid-cycles-among-module-contract-dependencies.md)

> **Hard rule:** Boundary direction: 0 references from the Catalog to Orders; 0 references from Orders
> to the Catalog outside its contracts; 0 cycles among the contract dependencies of every module
> present — the boundary suite, with a deliberately broken fixture for each direction and one for two
> modules that reference each other's contracts.
>
> — `spec.md §6, row «Boundary direction», abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-17 — cross-context, the boundary is crossed in one direction and checked

> **Given** the two example modules
> **When** the boundary suite runs
> **Then** it passes while Orders depends on the Catalog's contracts only, and it fails if Orders
> reaches any other part of the Catalog. It also holds a rule over every module present, not over
> this pair alone: the dependencies modules take on each other's contracts form no cycle. So it
> fails if the Catalog depends on any part of Orders, its contracts included, and it fails for any
> two modules that reference each other. Two modules that must talk both ways use a module event
> for one direction
>
> — `spec.md §5, AC-17, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Add the rule: build a graph with one node per module and one arrow for each declared reference to another module's `Contracts` project; fail on a cycle of any length; name the modules on the cycle in the message — `tests/ModularMonolith.ArchitectureTests/ModuleBoundaryRules.cs`
- [x] Read declared project references, as the isolation rule R3 does. Reuse its reader
- [x] Add the test over every module present, and four broken fixtures: the Catalog references Orders' contracts while Orders references the Catalog's; Orders references a Catalog project that is not `Contracts`; two modules reference each other's contracts; three modules form a ring — `tests/ModularMonolith.ArchitectureTests/ModuleBoundaryTests.cs`
- [x] Give the rule the next free number in the suite's comments, and keep each existing rule's fixture test

## Edge cases

| Case | Behaviour |
|---|---|
| One module references another module's contracts, one way | Passes |
| Two modules reference each other's contracts | Fails; the message names both modules |
| A ring of three modules | Fails; a pair check would pass it (ADR-0013) |
| Orders references `Catalog.Domain` or `Catalog.Application` | Fails by the isolation rule R3, with its own fixture |
| The Catalog references any Orders project, its contracts included | Fails |
| No module references another | Passes; the rule is not vacuous because the fixtures prove it can fail |

## Definition of Done

- [x] the cycle rule passes over every module present
- [x] each of the four broken fixtures makes its rule fail, and a test asserts that failure
- [x] the failure message names the modules on the cycle
- [x] the remaining rules R1 to R6 and their fixture tests still pass
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
