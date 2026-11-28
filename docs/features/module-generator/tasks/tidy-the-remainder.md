---
id: F8
title: "Tidy the remainder and say the sample is not idempotent"
layer: "app"
deps: []
blocks: []
acs: ["AC-04"]
files_hint: ["tests/ModularMonolith.ArchitectureTests/ModuleReferenceReadingTests.cs", ".template/module/create-module.sh", ".template/module/.template.config/template.json", "src/Modules/Orders/"]
owner: "Eugene Potashkin"
estimate: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-29 findings N12, N20, N23, N24"
---

# F8 — Tidy the remainder and say the sample is not idempotent

> Follow-up from the re-review of 2026-11-29. Findings **N12, N20, N23, N24** —
> see [review-2026-11-29.md](../_review/review-2026-11-29.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** —.

## Why

The sample is the pattern every generated module copies, so what it leaves unsaid it teaches.

## The finding

The architecture fixtures leave three temporary directories behind per run. MIGRATION_DIR is assigned and never read, and three template manifest excludes now match nothing. Test code omits a cancellation token in six places that have one, and one file carries a redundant using of its own namespace. And the sample is a retryable POST with no natural unique key and no idempotency test, which two rules files require.

## Acceptance criteria

- **AC-04** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Delete the fixtures' temporary directories after each test
- [ ] Remove the dead variable and the stale excludes
- [ ] Pass the cancellation token where one is available; drop the redundant using
- [ ] Say in the sample and the module README that the example is deliberately not idempotent, and why

## Definition of Done

- [ ] No temporary directory survives a run, and an author copying the sample is warned rather than misled
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
