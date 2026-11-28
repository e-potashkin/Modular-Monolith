---
id: F7
title: "Correct the smaller C# defects"
layer: "app"
deps: []
blocks: []
acs: ["AC-03"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/ModuleRegistry.cs", "tests/ModularMonolith.ArchitectureTests/"]
owner: "Eugene Potashkin"
estimate: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-29 findings N17, N18, N19, N22"
---

# F7 — Correct the smaller C# defects

> Follow-up from the re-review of 2026-11-29. Findings **N17, N18, N19, N22** —
> see [review-2026-11-29.md](../_review/review-2026-11-29.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** —.

## Why

Each produces a wrong or misleading answer at the moment someone is debugging.

## The finding

ExportedTypes catches everything but one type, so a fatal condition is re-typed as a load failure, and the odd filter exists only to let the test's injected reader throw. The collision message prints whichever spelling came first, so an Orders/ORDERS clash names only Orders. ProjectDependencies crashes with a bare duplicate-key error for two project files sharing a name, and does not filter bin or obj. And the isolation test's name and the suite's vacuity comment no longer match what it reads.

## Acceptance criteria

- **AC-03** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Catch the load failures by type and drop the when filter
- [ ] Print each module's own spelling in the collision message, and assert it
- [ ] Filter bin and obj, and name both paths on a duplicate
- [ ] Rename the isolation test and correct the class comment

## Definition of Done

- [ ] Each message names the thing the reader needs; the duplicate case reports both paths
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
