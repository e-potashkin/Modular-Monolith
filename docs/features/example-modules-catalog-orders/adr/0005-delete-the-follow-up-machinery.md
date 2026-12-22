---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
ticket: "none — roadmap step 10"
---

# 0005 — Delete the follow-up machinery from the kernel, the modules and the generator

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Eugene Potashkin (owner). Decided in `spec.md` on 2026-12-22 and recorded here; the `design` walk did not re-open it.

## Context

`orders-write-side` built machinery so that a command could report a domain-event handler that failed after the commit: the dispatch result, the follow-up report on the save, the follow-up mark on the order and the re-raise. The owner's review of 2026-12-22 found that it makes the example hard to read and that most services never need it. 23 source files mention it or the concurrency failure today.

## Decision drivers

- AC-16b: none of it remains in the modules, the shared kernel, the generator's sample or the rule files.
- `spec.md` §7: source files that mention it go to 0; the placement handler goes from 197 lines to at most 60.
- Quality goal 1 (exemplarity).

## Considered options

1. **Delete it everywhere** — remove `IDomainEventDispatchResult`, its implementation, `SaveReportingFollowUpFailureAsync`, the follow-up mark, the re-raise, their errors, boundary rule R7 and its tests.
2. **Keep it in the kernel as an option** — leave the types in the shared kernel, stop using them in the examples and the generator's sample, and drop rule R7. Rejected by the owner in `spec.md` on 2026-12-22; listed because it is the alternative a reader will ask about.

## Decision outcome

**Chosen:** Delete it everywhere. A kernel type that no example uses is machinery a module author still has to understand, and AC-16b's search must find nothing. Boundary rule R7 and its fixtures go in the same change, because a rule about a type that no longer exists cannot be kept.

## Consequences

**Positive**
- The shared kernel, the generator's sample and the rule files describe one shape.
- The boundary suite loses a rule that checked injection and not use.

**Negative**
- A service that needs to report failed follow-up work builds its own mechanism.
- The change is wide: the kernel, Orders, the template, two test projects, `AGENTS.md` and five rule files move together.

**Neutral**
- `orders-write-side/spec.md` is marked superseded when this feature merges.
- The generator's parity script compares a generated module with the template, so the template and its verification scripts change in the same pull request.

## Links

- Spec: [[../spec.md]]
- SAD: [[../sad.md]] §4
- Related ADR: [[0004-fail-the-request-from-a-host-exception-handler-when-a-domain-event-handler-fails]]
