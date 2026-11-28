---
id: R17
title: "Correct the five documents that still describe a replaced contract"
layer: "docs"
deps: ["R6", "R7", "R11"]
blocks: ["R18"]
acs: ["AC-12", "AC-16"]
files_hint: ["docs/features/module-generator/sad.md", "docs/features/module-generator/spec.md", "docs/architecture-map.md"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings S3, S4, S5, S6, S7"
---

# R17 — Correct the five documents that still describe a replaced contract

> Follow-up task from the review gate of 2026-11-28. Findings **S3, S4, S5, S6, S7** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** R6, R7, R11 · **Blocks:** R18.

## Why

AC-16 requires that no document still describes a contract that was replaced. These are the documents AC-16 is about.

## The finding

The AC-12 supersession never reached the design documents: Flow 4's unauthenticated branch still denies where the code answers, and two §6.1 sentences still say the generated module does not opt out. The §6 Coverage lead sentence claims every user story maps to a flow while its own table maps US-08 to none. The architecture map says nothing exists yet two lines above a sentence saying Orders exists, lists an `Inventory` module that does not exist, claims boundary enforcement the suite does not perform, and points `dotnet ef migrations add` at the wrong folder.

## Acceptance criteria

- **AC-12** — see [spec.md](../spec.md) §5.
- **AC-16** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Redraw Flow 4's unauthenticated branch as answering, because the sample opts out
- [ ] Correct the two §6.1 sentences and the §6 note that says a generated module does not opt out
- [ ] Reword the Coverage lead sentence to allow an explicit non-runtime reason
- [ ] Drop the "nothing exists yet" sentence and settle the `Inventory` row
- [ ] Restate the map's enforcement bullet as the rules the suite actually runs
- [ ] Correct the migrations output folder in both places

## Definition of Done

- [ ] No document describes the replaced AC-12 contract, and the architecture map matches the code it describes
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
