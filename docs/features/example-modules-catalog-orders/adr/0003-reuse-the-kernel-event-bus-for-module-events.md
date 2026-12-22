---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
ticket: "none — roadmap step 10"
---

# 0003 — Reuse the kernel event bus for module events and delete the integration-event contract

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Eugene Potashkin (owner). Chosen in the `design` walk on 2026-12-22.

## Context

The shared kernel's `Application` project already declares `IEventBus` and `IIntegrationEvent` from an earlier plan. Nothing implements or uses either. The glossary now gives 'event bus' to the in-process carrier of module events and reserves 'integration event' for service-to-service messaging through a broker, which this feature does not build. The contract chosen here is seen by every module's `Contracts` and `Application` projects.

## Decision drivers

- Glossary: *Event bus* and *Module event*, with the NOT-reference to integration events.
- `.claude/rules/system-design.md`: do not write code that assumes machinery that does not exist.
- Quality goal 2 (boundary integrity): a `Contracts` project is what another module references, so what it drags along matters.

## Considered options

1. **Reuse `IEventBus`, plain records** — `PublishAsync` accepts any module event, `IModuleEventHandler<T>` is added, `IIntegrationEvent` is deleted, and a module event is a plain record with no marker interface.
2. **Reuse `IEventBus`, with a marker** — rename `IIntegrationEvent` to `IModuleEvent`, keep its identifier and timestamp, and make every module event implement it.
3. **Separate bus, keep the old pair** — leave `IEventBus` and `IIntegrationEvent` for the later messaging step and add `IModuleEventBus`.

## Decision outcome

**Chosen:** Reuse `IEventBus`, plain records. The code name then means what the glossary term means, no unused interface stays in the kernel, and a module's `Contracts` project keeps zero project references. `IEventBus` and `IModuleEventHandler<T>` live in `SharedKernel.Application/Messaging`; the publishing module's domain-event handler takes `IEventBus`, and the reacting module's `Application` project implements `IModuleEventHandler<T>`.

## Consequences

**Positive**
- A consumer of a `Contracts` project references records and interfaces only, not the shared kernel.
- The kernel holds no contract without an implementation.

**Negative**
- Nothing at compile time marks a type as a module event; any class can be published.
- No shared event identifier exists, so a handler cannot detect a repeated delivery by itself.

**Neutral**
- The service-to-service step adds its own integration-event contract when it is built. The `outbox_messages` table in the `core` schema is left as it is.
- `IModuleEventHandler<T>` is a kernel interface of its own and does not derive from the mediator's notification handler; the reader resolves it from the container directly.

## Links

- Spec: [[../spec.md]]
- SAD: [[../sad.md]] §4
- Related ADR: [[0002-deliver-module-events-through-an-in-memory-channel-and-a-hosted-reader]]
