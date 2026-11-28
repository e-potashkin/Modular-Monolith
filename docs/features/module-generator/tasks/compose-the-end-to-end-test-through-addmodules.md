---
id: G1
title: "Compose the end-to-end test the way the host composes"
layer: "tests"
deps: []
blocks: []
acs: ["AC-02", "AC-11"]
files_hint: ["src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/", ".template/module/content/"]
owner: "Eugene Potashkin"
estimate: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-30 findings T2, S5"
---

# G1 — Compose the end-to-end test the way the host composes

> Follow-up from the third review, 2026-11-30. Findings **T2, S5** —
> see [review-2026-11-30.md](../_review/review-2026-11-30.md).

## Why

AC-11 says the module is found and its operations answer. Nothing exercised the line that puts a discovered module's controllers into the routing pipeline: deleting it leaves all 104 tests passing.

## The finding

The end-to-end test calls the module's registrations directly, so OrdersModule.RegisterServices and ModuleRegistry.AddModules never run, while its own comment claims it makes the same registrations the host makes. A module whose IModule stopped registering its persistence, or whose controllers never reached MVC, would still pass.

## Acceptance criteria

- **AC-02** — see [spec.md](../spec.md) §5.
- **AC-11** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Build the test host through AddModules, so the module registers itself through its own IModule
- [ ] Confirm the application-part line is now exercised: removing it must fail a test
- [ ] Mirror in the template

## Definition of Done

- [ ] Deleting mvc.AddApplicationPart fails a test
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
