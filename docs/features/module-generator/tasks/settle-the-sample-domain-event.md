---
id: R6
title: "Settle what the sample's domain event does"
layer: "domain"
deps: []
blocks: ["R17", "R18"]
acs: ["AC-04"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Order.cs", "src/Modules/Orders/README.md", ".claude/rules/system-design.md", ".template/module/content/"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings C5"
---

# R6 — Settle what the sample's domain event does

> Follow-up task from the review gate of 2026-11-28. Findings **C5** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** R17, R18.

## Why

AC-04 says the example teaches the conventions. A half-taught pattern teaches the wrong thing.

## The finding

`Order.Place` raises `OrderPlaced`. The module's context implements `IUnitOfWork` with the inherited `SaveChangesAsync`, and no dispatcher exists anywhere in the shared kernel — only the abstractions. `.claude/rules/system-design.md` describes dispatch as current behaviour, so the event accumulates on the tracked aggregate and is never published or cleared.

## Acceptance criteria

- **AC-04** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Decide: dispatch and clear in the unit of work, or state plainly that dispatch is a later roadmap step
- [ ] Say the decision in the sample's comment and in the module README
- [ ] Correct `.claude/rules/system-design.md` if dispatch is not built
- [ ] Mirror in the template

## Definition of Done

- [ ] The sample either dispatches and clears its events, or says in the code and the README that dispatch is not built yet; the rules file agrees
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
