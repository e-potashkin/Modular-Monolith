---
id: R11
title: "Emit the module's initial migration as part of generation"
layer: "migration"
deps: ["R9"]
blocks: ["R13", "R14", "R17", "R18"]
acs: ["AC-02"]
files_hint: [".template/module/create-module.sh", ".template/module/verify/verify-migration.sh", ".template/module/content/src/Modules/ModuleName/README.md"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings S2"
---

# R11 — Emit the module's initial migration as part of generation

> Follow-up task from the review gate of 2026-11-28. Findings **S2** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** R9 · **Blocks:** R13, R14, R17, R18.

## Why

AC-02 says the module's migrations have been applied by the migration pass. A generated module has none, so the pass creates neither its schema nor its table.

## The finding

The generator writes no migration, and the CLI contract lists only created files, changed files and elapsed time — it records no manual follow-up. `verify-migration.sh` runs `dotnet ef migrations add` itself before asserting, which is why the gap never showed.

## Acceptance criteria

- **AC-02** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Run `dotnet ef migrations add InitialCreate` into `Persistence/Migrations` as part of generation
- [ ] Roll the migration back with everything else when a later step fails
- [ ] Report the migration among the created files
- [ ] Drop the step from `verify-migration.sh`, which must now assert on what the generator produced
- [ ] Correct the module README, which says the generator does not create a migration

## Definition of Done

- [ ] A freshly generated module migrates with no further command; `verify-migration.sh` adds no migration of its own
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
