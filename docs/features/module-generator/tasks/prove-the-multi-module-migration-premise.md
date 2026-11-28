---
id: R13
title: "Exercise AC-13's multi-module premise against a database"
layer: "tests"
deps: ["R11"]
blocks: ["R14", "R18"]
acs: ["AC-13"]
files_hint: [".template/module/verify/verify-migration.sh"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings S8"
---

# R13 — Exercise AC-13's multi-module premise against a database

> Follow-up task from the review gate of 2026-11-28. Findings **S8** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** R11 · **Blocks:** R14, R18.

## Why

AC-13 is given more than one module registered in the same service. The proof runs one.

## The finding

`verify-migration.sh` generates a single module plus `core`. The only multi-target ordering check is over fabricated targets and touches no database. `verify-solution-filter.sh` already generates a second module, so the fixture exists.

## Acceptance criteria

- **AC-13** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Generate a second module in `verify-migration.sh`
- [ ] Assert both history tables sit in their own schemas after one pass
- [ ] Assert the platform tables migrated before either module

## Definition of Done

- [ ] The script proves per-schema history and core-first ordering with two modules present
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
