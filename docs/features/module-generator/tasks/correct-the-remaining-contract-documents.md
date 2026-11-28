---
id: F2
title: "Correct the remaining contract documents and the elapsed-time measure"
layer: "docs"
deps: ["F5"]
blocks: []
acs: ["AC-04", "AC-06", "AC-07", "AC-16"]
files_hint: ["docs/features/module-generator/data-model.md", "docs/features/module-generator/contracts/cli.md", ".template/module/create-module.sh"]
owner: "Eugene Potashkin"
estimate: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-29 findings N3, N4, N5"
---

# F2 — Correct the remaining contract documents and the elapsed-time measure

> Follow-up from the re-review of 2026-11-29. Findings **N3, N4, N5** —
> see [review-2026-11-29.md](../_review/review-2026-11-29.md).

## Place in the sequence

- **Blocked by:** F5 · **Blocks:** —.

## Why

AC-16 forbids a document describing a contract the code replaced, and a non-functional requirement measured by the wrong number measures nothing.

## The finding

data-model.md still says the unit of work dispatches the sample's domain event. cli.md omits exit code 5, names three of the five collision sites, and does not list the new next-step line, while still claiming a non-zero exit never leaves a half-made module. The reported elapsed time now includes a package restore and two builds, and the §6 target excludes restore and is measured by that very number.

## Acceptance criteria

- **AC-04** — see [spec.md](../spec.md) §5.
- **AC-06** — see [spec.md](../spec.md) §5.
- **AC-07** — see [spec.md](../spec.md) §5.
- **AC-16** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Amend data-model.md to match the R6 wording
- [ ] Add exit 5, the two extra collision sites and the next-step line to cli.md; qualify the half-made-module sentence
- [ ] Report the migration step's time separately from the elapsed time, so the number means what §6 says
- [ ] Assert the reported shape in verify-wrapper-rollback.sh, where the elapsed line is already parsed

## Definition of Done

- [ ] No document describes a replaced contract, and the reported elapsed time excludes the migration build
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
