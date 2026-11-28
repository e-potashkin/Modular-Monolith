---
id: R2
title: "Refuse a duplicate module name or schema, and name the assembly on a load failure"
layer: "wiring"
deps: []
blocks: ["R18"]
acs: []
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/ModuleRegistry.cs", "tests/ModularMonolith.SharedKernel.Tests/Modules/ModuleRegistryTests.cs"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings C2, C7"
---

# R2 — Refuse a duplicate module name or schema, and name the assembly on a load failure

> Follow-up task from the review gate of 2026-11-28. Findings **C2, C7** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** R18.

## Why

CLAUDE.md rule 1 — a module owns its schema. AC-10 requires the service to fail loudly and say what it searched.

## The finding

`AddModules` registers every `IModule` it finds. Two types carrying the same `[Module]` name, or names differing only in capitalisation, both register and both own the same schema, silently. Separately, `GetExportedTypes()` throws out of the LINQ chain without naming the assembly, losing the context `ModuleDiscovery.Load` deliberately adds.

## Acceptance criteria

No acceptance criterion: a quality finding from the 2026-11-28 review.

## Checklist

- [ ] Throw an `InvalidOperationException` naming the colliding types when `Name` or `Schema` repeats, compared ordinal-ignore-case
- [ ] Wrap the per-assembly `GetExportedTypes()` so the failure names the assembly

## Definition of Done

- [ ] A fixture with two modules sharing a name fails with both type names in the message; a load failure names the assembly
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
