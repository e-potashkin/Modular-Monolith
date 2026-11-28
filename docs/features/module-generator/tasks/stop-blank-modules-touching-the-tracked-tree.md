---
id: R10
title: "Make blank-modules.sh refuse the tracked tree"
layer: "app"
deps: []
blocks: ["R14", "R18"]
acs: []
files_hint: [".template/module/blank-modules.sh"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings G8"
---

# R10 — Make blank-modules.sh refuse the tracked tree

> Follow-up task from the review gate of 2026-11-28. Findings **G8** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** R14, R18.

## Why

Handed the repository root it deletes the real `src/Modules/`, `solution-filters/` and the shared wire contracts. The only thing standing between that and a developer is a comment.

## The finding

The guard is `[ -f "$W/ModularMonolith.slnx" ]`, which the real checkout satisfies. Five scripts invoke it with a path built from a scratch variable.

## Acceptance criteria

No acceptance criterion: a quality finding from the 2026-11-28 review.

## Checklist

- [ ] Refuse when the target resolves to the repository that holds the script
- [ ] Or require a sentinel the copy step writes, and have every caller write it

## Definition of Done

- [ ] Running it against the repository root exits non-zero and deletes nothing
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
