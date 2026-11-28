---
id: R16
title: "Correct the image build inputs"
layer: "app"
deps: []
blocks: ["R18"]
acs: []
files_hint: ["Dockerfile", ".dockerignore"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings G11, G12"
---

# R16 — Correct the image build inputs

> Follow-up task from the review gate of 2026-11-28. Findings **G11, G12** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** R18.

## Why

The container build runs the analysers with warnings as errors. Given different inputs it reaches a different verdict from the automated build.

## The finding

The image copies the ruleset but not `.editorconfig`, which carries the severity settings, so the container build runs the IDE analysers at their defaults. And `.dockerignore`'s `tests/` is anchored at the context root, so since module tests moved into `src/Modules/<Module>/tests/` every module's test projects enter the build context.

## Acceptance criteria

No acceptance criterion: a quality finding from the 2026-11-28 review.

## Checklist

- [ ] Copy `.editorconfig` with the other build inputs
- [ ] Exclude module test projects from the build context

## Definition of Done

- [ ] The container build sees the same severities as the automated build, and no module test project enters the context
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
