---
id: R18
title: "Reprove that the Orders module is still generator output"
layer: "wiring"
deps: ["R1", "R2", "R3", "R4", "R5", "R6", "R7", "R8", "R9", "R10", "R11", "R12", "R13", "R14", "R15", "R16", "R17"]
blocks: []
acs: ["AC-17"]
files_hint: ["src/Modules/Orders/", ".template/module/content/", "shared/ModularMonolith.Contracts/"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings AC-17 regression guard"
---

# R18 — Reprove that the Orders module is still generator output

> Follow-up task from the review gate of 2026-11-28. Findings **AC-17 regression guard** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** R1, R2, R3, R4, R5, R6, R7, R8, R9, R10, R11, R12, R13, R14, R15, R16, R17 · **Blocks:** —.

## Why

AC-17 requires the first real module to be generator output, and any correction to the output to be fixed in the generator as well. Half these tasks change both the template and the Orders module.

## The finding

Every edit made to Orders without the same edit in the template breaks AC-17 silently. The review proved parity once, by hand.

## Acceptance criteria

- **AC-17** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Token-substitute the template and diff it against the Orders module and its wire contracts
- [ ] Fix any file that drifted, in the generator
- [ ] Run the whole gate: build, test, format

## Definition of Done

- [ ] The token-substituted template is byte-identical to the Orders module outside the migrations folder, and the full gate is clean
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
