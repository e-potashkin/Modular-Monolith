---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
ticket: "none — roadmap step 10"
---

# 0009 — Publish the module event from a Catalog domain-event handler

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Eugene Potashkin (owner). Decided in `spec.md` on 2026-12-22 and recorded here; the `design` walk did not re-open it.

## Context

When a product is discontinued, the Catalog must publish the module event that Orders reacts to. `spec.md` AC-13 and AC-15 place that step in a domain-event handler beside the command handler, and state it instead of hiding it. This is also the only place in the two modules where a raised domain event reaches a handler.

## Decision drivers

- AC-13: the Catalog does this without knowing that Orders exists.
- `spec.md` §7: 'a domain event reaching a handler' keeps a worked instance.
- `.claude/rules/system-design.md`: the domain-event handler is the translation point between an in-module fact and what leaves the module.

## Considered options

1. **Domain-event handler publishes** — the command handler saves; the interceptor dispatches the domain event after the commit; a Catalog handler for it hands the module event to `IEventBus`.
2. **Command handler publishes after its save** — the command handler calls `IEventBus` itself once the save returns. Rejected by the owner in `spec.md` on 2026-12-22; listed because it is the alternative a reader will ask about.

## Decision outcome

**Chosen:** Domain-event handler publishes. The command handler stays a load, a transition and a save, publishing happens after the commit by construction, and the example keeps one visible use of the dispatcher.

## Consequences

**Positive**
- An event is never published for a change that was not stored.
- The conventions table can point at one handler for 'a domain event reaching a handler'.

**Negative**
- One step of the use case lives outside the command handler; AC-15 requires that the module's README and the conventions table say so.
- If this handler fails, the product stays discontinued, the request reports failure and Orders is never told (AC-16).

**Neutral**
- Publishing is a write to an in-memory channel, so this handler adds no database round trip.
- The domain event and the module event are two types with the same plain meaning; their names must stay distinguishable in the handler that maps one to the other.

## Links

- Spec: [[../spec.md]]
- SAD: [[../sad.md]] §4
- Related ADR: [[0002-deliver-module-events-through-an-in-memory-channel-and-a-hosted-reader]], [[0004-fail-the-request-from-a-host-exception-handler-when-a-domain-event-handler-fails]]
