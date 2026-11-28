---
id: R1
title: "Stop the module re-registering the mediator and the validators"
layer: "wiring"
deps: []
blocks: ["R3", "R18"]
acs: []
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Application/DependencyInjection.cs", ".template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Application/DependencyInjection.cs", "tests/ModularMonolith.Host.Tests/"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings C1"
---

# R1 — Stop the module re-registering the mediator and the validators

> Follow-up task from the review gate of 2026-11-28. Findings **C1** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** R3, R18.

## Why

`.claude/rules/csharp.md` — "Never register the mediator in a module. It is registered once at host level"; `.claude/rules/dotnet.md` — "Modules never re-register shared infrastructure."

## The finding

The module's `AddApplication()` calls `AddSharedApplication(own assembly)`, which registers the mediator, the open behaviours and the validators. The host already did exactly that for every discovered module assembly. `ValidationBehavior` resolves `IEnumerable<IValidator<TRequest>>` and does not de-duplicate, so each validator can run twice and report each failure twice.

## Acceptance criteria

No acceptance criterion: a quality finding from the 2026-11-28 review.

## Checklist

- [ ] Make the module's `AddApplication()` register only module-owned services
- [ ] Make the same change in the template
- [ ] The behaviours and the mediator stay registered once, by the host

## Definition of Done

- [ ] A host-level test resolves exactly one `IValidator<PlaceOrderCommand>`, and a request with one validation failure reports it once
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
