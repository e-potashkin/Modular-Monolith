---
id: R8
title: "Test the feature gate, the logging behaviour and the flag source"
layer: "tests"
deps: []
blocks: ["R18"]
acs: []
files_hint: ["tests/ModularMonolith.SharedKernel.Tests/"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings C6"
---

# R8 — Test the feature gate, the logging behaviour and the flag source

> Follow-up task from the review gate of 2026-11-28. Findings **C6** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** R18.

## Why

One of the three is a security property of this change: the error log must carry types and codes only, never a description, which can carry caller input.

## The finding

No test anywhere mentions `FeatureFlagBehavior`, `LoggingBehavior`, `ConfigurationFeatureFlags` or `ApplicationStartedHealthCheck`. Three stated guarantees are unverified.

## Acceptance criteria

No acceptance criterion: a quality finding from the 2026-11-28 review.

## Checklist

- [ ] A gated request with its flag off returns the declared error and reaches neither the validator nor the handler
- [ ] A flag is off for an absent and for a malformed configuration value
- [ ] The logging behaviour's error summary carries type and code only, and neither description nor payload
- [ ] The started health check reports unhealthy before the application has started

## Definition of Done

- [ ] Four tests, each failing against an implementation that breaks the guarantee it covers
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
