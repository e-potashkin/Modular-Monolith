---
id: R7
title: "Make the module-isolation rule read project references, not compiled ones"
layer: "tests"
deps: []
blocks: ["R17", "R18"]
acs: ["AC-03"]
files_hint: ["tests/ModularMonolith.ArchitectureTests/ModuleBoundaryTests.cs", "tests/ModularMonolith.ArchitectureTests/ModuleBoundaryRules.cs"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings C4"
---

# R7 — Make the module-isolation rule read project references, not compiled ones

> Follow-up task from the review gate of 2026-11-28. Findings **C4** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** R17, R18.

## Why

ADR-0002 cites this exact blind spot as the reason discovery reads the dependency manifest.

## The finding

`GetReferencedAssemblies()` lists only assemblies whose types the compiler kept. A module that adds a project reference to another module's Infrastructure and has not yet used a type from it passes the rule.

## Acceptance criteria

- **AC-03** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Build the dependency map from each module `.csproj`'s `ProjectReference` elements — the wiring rule already parses them — or read the compile libraries from the dependency context
- [ ] Keep the broken-fixture tests green

## Definition of Done

- [ ] A module project with an unused forbidden project reference fails the rule
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
