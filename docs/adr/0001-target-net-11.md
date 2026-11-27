---
status: Accepted
owner: "Eugene Potashkin"
reviewers: []
updated_at: "2026-11-27"
feature_size: "XL"
ticket: ""
---

# 0001 — Target .NET 11

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin

## Context

The skeleton is a starting point new services will inherit for years, so its target framework is
the one decision every future project is stuck with from its first commit. .NET 11 reached general
availability on 2026-11-10. It is a standard-term release: support ends 2028-11-14 — the same date
as the current long-term release, .NET 10.

## Decision drivers

- The skeleton should not look dated on the day it is written.
- Support lifetime matters for a foundation others build on.
- Only the .NET 10 SDK is installed on the development machine today.

## Considered options

1. **Target .NET 11** — newest language and runtime features, standard-term support.
2. **Target .NET 10** — long-term support, already installed, identical end-of-support date.
3. **Multi-target both** — libraries compile against both; the host still picks one.

## Decision outcome

**Chosen: Option 1, target .NET 11.** The owner chose it with the support-window fact stated
explicitly: .NET 11 buys no extra support lifetime over .NET 10, because both end on 2028-11-14.
The deciding factor was current language and runtime features rather than support duration.
Multi-targeting was rejected because an executable host cannot usefully multi-target, so it would
have added conditional-compilation noise to a skeleton meant to teach.

## Consequences

**Positive**
- Current language and runtime features are available from the first line.
- The skeleton does not need a framework bump in its first year.

**Negative**
- No support-lifetime gain over the long-term release.
- .NET 12 is expected to be the next long-term release, so projects built on this skeleton face a
  framework bump sooner than if they had started on .NET 10.
- The .NET 11 SDK must be installed before any build.

**Neutral**
- Moving to .NET 12 later is a routine target-framework change, not a rewrite.

## Links

- Idea brief: [[../idea-brief.md]]
- Architecture map: [[../architecture-map.md]]
