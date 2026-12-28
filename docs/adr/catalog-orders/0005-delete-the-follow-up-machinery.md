---
status: Accepted
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
---

# 0005 — Delete the follow-up machinery from the kernel, the modules and the generator

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Project owner. Decided on 2026-12-22 with the requirements; the design did not re-open it.

## Context

The first Orders write side built machinery so that a command could report a domain-event handler that failed after the commit: the dispatch result, the follow-up report on the save, the follow-up mark on the order and the re-raise. The owner's review of 2026-12-22 found that it makes the example hard to read and that most services never need it. 23 source files mention it or the concurrency failure today.

## Decision drivers

- None of it remains in the modules, the shared kernel, the generator's sample or the rule files.
- Source files that mention it go to 0; the placement handler goes from 197 lines to at most 60.
- Exemplarity.

## Considered options

1. **Delete it everywhere** — remove `IDomainEventDispatchResult`, its implementation, `SaveReportingFollowUpFailureAsync`, the follow-up mark, the re-raise, their errors, boundary rule R7 and its tests.
2. **Keep it in the kernel as an option** — leave the types in the shared kernel, stop using them in the examples and the generator's sample, and drop rule R7. Rejected by the owner on 2026-12-22; listed because it is the alternative a reader will ask about.

## Decision outcome

**Chosen:** Delete it everywhere. A kernel type that no example uses is machinery a module author still has to understand, and a search for it must find nothing. Boundary rule R7 and its fixtures go in the same change, because a rule about a type that no longer exists cannot be kept.

## Consequences

**Positive**
- The shared kernel, the generator's sample and the rule files describe one shape.
- The boundary suite loses a rule that checked injection and not use.

**Negative**
- A service that needs to report failed follow-up work builds its own mechanism.
- The change is wide: the kernel, Orders, the template, two test projects, `AGENTS.md` and five rule files move together.

**Neutral**
- The generator's parity script compares a generated module with the template, so the template and its verification scripts change in the same pull request.

## Links

- Related ADR: [ADR-0004](./0004-fail-the-request-from-a-host-exception-handler-when-a-domain-event-handler-fails.md)
