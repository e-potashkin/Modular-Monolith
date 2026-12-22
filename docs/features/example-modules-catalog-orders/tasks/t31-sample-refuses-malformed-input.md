---
id: T31
title: "Refuse a missing moment and a NUL character in the generator's sample"
layer: "app"
deps: []
blocks: ["T34"]
acs: ["AC-18"]
files_hint: [".template/module/content/shared/ModularMonolith.Contracts/ModuleName/Requests/PlaceEntityNameRequest.cs", ".template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Application/Commands/PlaceEntityName/PlaceEntityNameCommandValidator.cs", ".template/module/content/src/Modules/ModuleName/tests/ModularMonolith.Modules.ModuleName.UnitTests/PlaceEntityNameCommandValidatorTests.cs", ".template/module/content/src/Modules/ModuleName/tests/ModularMonolith.Modules.ModuleName.ApiTests/ModuleNameControllerTests.cs"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T31 — Refuse a missing moment and a NUL character in the generator's sample

Follow-up to the second review of 2026-12-22: [review-2026-12-22-2.md](../_review/review-2026-12-22-2.md).

## Findings to resolve

### F30 — [stage-2] The generator's sample keeps two input defects the Catalog no longer has

- **Where:** `.template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Application/Commands/PlaceEntityName/PlaceEntityNameCommandValidator.cs:13`, `.template/module/content/shared/ModularMonolith.Contracts/ModuleName/Requests/PlaceEntityNameRequest.cs:7`
- **Touches:** AC-18 by intent; F2 and F12 again
- **Severity:** minor. Confirmed by reading.
- **Problem:** A missing `placedOn` becomes year 1. A name with U+0000 passes the validator, and PostgreSQL refuses it.
- **Fix:** Require `PlacedOn` in the request, and refuse the character in the name rule.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

### AC-18 (US-09) — the generated module shows the same shape

> **Given** a skeleton maintainer generating a new module
> **When** the generator finishes
> **Then** the sample it wrote builds, its handler is a flat handler with one plain save, its
> aggregate uses a factory and a transition method, and the generator's own verification scripts
> pass
>
> — `spec.md §5, AC-18, verbatim`

## Definition of Done

- [x] In a generated module, a request without placedOn and a name with a NUL character each answer 400, and a test covers each.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
