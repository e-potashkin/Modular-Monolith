---
id: R5
title: "Replace the two tautological tests in the generated module"
layer: "tests"
deps: ["R3"]
blocks: ["R18"]
acs: []
files_hint: ["src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests/", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.ApiTests/", ".template/module/content/src/Modules/ModuleName/tests/"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings C10"
---

# R5 — Replace the two tautological tests in the generated module

> Follow-up task from the review gate of 2026-11-28. Findings **C10** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** R3 · **Blocks:** R18.

## Why

They are copied into every module the generator makes, so a weak test multiplies.

## The finding

`ApplicationRegistrationTests` asserts only that a fluent extension returns its receiver. `ModuleNameModuleTests` asserts the schema equals the module name lower-cased, restating `ModuleBase`'s implementation rather than constraining it.

## Acceptance criteria

No acceptance criterion: a quality finding from the 2026-11-28 review.

## Checklist

- [ ] Make the registration test resolve the module's own registrations from the built provider
- [ ] Hard-code the expected schema literal rather than recomputing it
- [ ] Mirror both in the template

## Definition of Done

- [ ] Neither test passes against an implementation that does the wrong thing
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
