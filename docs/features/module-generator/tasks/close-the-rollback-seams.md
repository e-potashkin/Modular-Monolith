---
id: R12
title: "Close the rollback seams: the untested filter path and the assertion that cannot fail"
layer: "tests"
deps: ["R9"]
blocks: ["R14", "R18"]
acs: ["AC-07"]
files_hint: [".template/module/create-module.sh", ".template/module/verify/verify-wrapper-rollback.sh"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings G6, G9"
---

# R12 — Close the rollback seams: the untested filter path and the assertion that cannot fail

> Follow-up task from the review gate of 2026-11-28. Findings **G6, G9** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** R9 · **Blocks:** R14, R18.

## Why

AC-07 requires the checkout to be as it was. One rollback path is dead code under test and leaves a folder behind.

## The finding

`CREATE_MODULE_FORCE_FAIL=filter` is the only seam no verify script sets. That path is also wrong: `write_filter` creates the filter directory before it can fail, while rollback removes only the file, so a checkout that had no `solution-filters/` keeps an empty one. Separately, the "does not resemble success" assertion greps for phrasings the generator never prints, so it passes whatever the rollback path outputs.

## Acceptance criteria

- **AC-07** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Remove the filter directory on rollback when the generator created it
- [ ] Exercise the filter seam in `verify-wrapper-rollback.sh`
- [ ] Assert on what the real success report contains, so the check can fail

## Definition of Done

- [ ] The filter seam is exercised, the tree is byte-identical after it, and the success assertion fails when handed a real success report
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
