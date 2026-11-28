---
id: G3
title: "Close the remaining Docker hole and correct the elapsed figure"
layer: "tests"
deps: []
blocks: ["G5"]
acs: ["AC-08"]
files_hint: ["src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/OrdersDatabase.cs", ".template/module/create-module.sh", "docs/features/module-generator/contracts/cli.md"]
owner: "Eugene Potashkin"
estimate: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-30 findings S4, S8"
---

# G3 — Close the remaining Docker hole and correct the elapsed figure

> Follow-up from the third review, 2026-11-30. Findings **S4, S8** —
> see [review-2026-11-30.md](../_review/review-2026-11-30.md).

## Why

Both fixes from the last round stopped just short of what their findings asked.

## The finding

A TimeoutException anywhere in the chain still reads as an absent daemon, and Testcontainers raises exactly that when a container starts but its wait strategy never completes — a resource limit or a misconfigured image. And the elapsed figure subtracts the whole migration step, so the generator's own build and the EF invocation are removed from a number §6 says excludes only package restore.

## Acceptance criteria

- **AC-08** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Treat only an unreachable daemon as unavailable; drop the timeout from the pattern
- [ ] Remove the dead inner-exception arm
- [ ] Subtract only the restores from the elapsed figure, and say so in the report and the contract
- [ ] Mirror in the template

## Definition of Done

- [ ] A container that starts but never becomes ready fails rather than skipping; the elapsed figure excludes only package restore
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
