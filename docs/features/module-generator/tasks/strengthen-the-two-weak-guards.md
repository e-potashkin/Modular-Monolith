---
id: F4
title: "Make the two weak guards bite"
layer: "tests"
deps: []
blocks: []
acs: []
files_hint: ["tests/ModularMonolith.Host.Tests/SharedRegistrationTests.cs", "src/Modules/Orders/tests/", ".template/module/content/"]
owner: "Eugene Potashkin"
estimate: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-29 findings N15, N16"
---

# F4 — Make the two weak guards bite

> Follow-up from the re-review of 2026-11-29. Findings **N15, N16** —
> see [review-2026-11-29.md](../_review/review-2026-11-29.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** —.

## Why

A guard that cannot catch the regression it names is worse than none: it reads as cover.

## The finding

The guard against a module registering shared infrastructure matches only IPipelineBehavior<,>, so a module calling AddMediatR directly — the exact regression it exists to stop — passes. And nothing proves the closed-by-default posture: the reflection test passes with UseAuthorization() deleted, and the only endpoint the suite calls is the sample, which opts out.

## Acceptance criteria

No acceptance criterion: a quality finding from the 2026-11-29 review.

## Checklist

- [ ] Assert the module registers no IMediator, ISender, IValidator<> or IPipelineBehavior<,>
- [ ] Add a closed controller to the test project and prove it raises with no scheme and answers with one
- [ ] Mirror the module-side guard in the template

## Definition of Done

- [ ] A module calling AddMediatR fails the guard, and deleting UseAuthorization fails the posture test
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
