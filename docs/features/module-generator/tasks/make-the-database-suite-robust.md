---
id: F6
title: "Make the database suite robust"
layer: "tests"
deps: []
blocks: ["F1"]
acs: []
files_hint: ["src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.ApiTests/", ".template/module/content/", ".github/workflows/ci.yml"]
owner: "Eugene Potashkin"
estimate: "M"
status: "done"
step: "COMMIT"
source: "review-2026-11-29 findings N13, N14, N21"
---

# F6 — Make the database suite robust

> Follow-up from the re-review of 2026-11-29. Findings **N13, N14, N21** —
> see [review-2026-11-29.md](../_review/review-2026-11-29.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** F1.

## Why

The suite that proves the migrated schema is the one that must not pass by accident.

## The finding

The three tests share one container and one schema with no [NotInParallel], while TUnit parallelises by default; each truncates the schema in [Before(Test)] while another asserts SingleAsync(). The unavailability catch swallows every exception, so a wrong image tag or a registry failure reports no container and the suite goes green. And the test host leaks when StartAsync throws, because the object is never constructed and the caller's await using never runs.

## Acceptance criteria

No acceptance criterion: a quality finding from the 2026-11-29 review.

## Checklist

- [ ] Serialise the tests that share the container
- [ ] Narrow the catch to an unreachable daemon, and add an opt-in that forbids skipping, which the automated build sets
- [ ] Dispose the host when startup fails
- [ ] Mirror in the template

## Definition of Done

- [ ] The suite cannot pass silently when the container fails to start for any reason other than a missing daemon
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
