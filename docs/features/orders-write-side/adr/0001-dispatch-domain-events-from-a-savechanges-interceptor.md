---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-11-28"
feature_size: "L"
ticket: "roadmap step 4 — orders-write-side"
---

# 0001 — Dispatch domain events from a shared-kernel SaveChanges interceptor

- **Status:** Accepted
- **Date:** 2026-11-28
- **Deciders:** Eugene Potashkin, Tech Lead

## Context

The shared kernel has declared the domain-event abstractions since it was written — `IDomainEvent`,
`AggregateRoot.Raise`, `AggregateRoot.ClearDomainEvents()`, `DomainEventNotification<TDomainEvent>`
and `IDomainEventHandler<TDomainEvent>` — and **nothing publishes them**. An aggregate that raises
an event today accumulates it and no handler ever sees it. This feature builds the missing half, so
that roadmap step 5 inherits a translation point from domain event to integration event rather than
building one as its first act.

The brownfield scan found exactly two places the dispatch could hook. `OrdersDbContext` implements
`IUnitOfWork` directly and does not override `SaveChangesAsync`; there is no `SaveChangesInterceptor`,
no transaction wrapper and no decorator around `SaveChanges` anywhere in the shared kernel.

## Decision drivers

- Quality goal 3 — recoverability of post-commit work: handlers must run after the commit, and a
  handler that fails must be visible rather than silent (`spec.md` AC-13, AC-13b).
- Quality goal 2 — exemplarity: the Orders module is the reference a module author copies, and a
  convention that can be forgotten is a convention that erodes (`spec.md` §7 KPI).
- `.claude/rules/system-design.md`: "the unit of work dispatches them after `SaveChanges`".
- §2 Constraints: no new NuGet package — MediatR's `IPublisher` is already registered and must be
  the transport.
- `AGENTS.md`: adding a module means declaring a dependency on it and editing nothing else.

## Considered options

1. **A `SaveChangesInterceptor` registered once in `ModuleDataAccess.AddModuleDataAccess`** —
   collects events from the `ChangeTracker` in `SavingChangesAsync`, publishes in
   `SavedChangesAsync`, which runs after the commit. Every module inherits it.
2. **`OrdersDbContext` overrides `SaveChangesAsync`** — the context already implements `IUnitOfWork`,
   so it calls `base.SaveChangesAsync` and then publishes. Visible in the module's own code; each
   new module repeats it.

## Decision outcome

**Chosen: option 1, the shared-kernel interceptor.** The deciding driver is exemplarity read
honestly. Option 2 is the more *legible* of the two — a module author sees fifteen lines in their
own context and understands the whole chain — but legibility that depends on remembering is not a
convention, it is a habit. A module whose author omits the override gets silence: events accumulate,
no handler runs, and no test in that module goes red, because nothing asserts on a mechanism the
module never wired. Option 1 cannot be forgotten, and the `ChangeTracker` is in any case the only
place that knows which aggregates took part in the unit of work.

Events are held as `IDomainEvent`, while MediatR needs the closed generic
`DomainEventNotification<TConcreteEvent>`. The interceptor therefore closes the generic at runtime
and caches the resulting delegate per event type.

Handler failures are collected, not thrown: the interceptor records them on a scoped accumulator the
command handler reads after `SaveChangesAsync` returns, so the handler can return `ErrorOr` rather
than the repository growing an exception path. The dispatcher makes **one pass** over the events the
committed unit of work raised — an event a handler raises in turn is not dispatched in the same pass.

## Consequences

**Positive**
- Every module present, and every module the generator produces later, dispatches domain events
  with no per-module code and no generator change.
- The hook sits exactly at the commit boundary, which is what `system-design.md` describes.
- Step 5 inherits a working synchronous half and has one job instead of two.

**Negative**
- The mechanism is invisible in module code. A module author reading `src/Modules/Orders/` sees an
  aggregate raising events and no delivery; they must look in the shared kernel to find it. The
  module's documentation has to point at it, because the code will not.
- Closing the generic at runtime is reflection, which is harder to read than a direct call and
  hides a type error until the first dispatch of that event type.
- `SavedChangesAsync` runs inside the `SaveChangesAsync` call, so a slow handler is inside the
  request's response time and counts against the p95 ≤ 200 ms target in `spec.md` §6.

**Neutral**
- **The only way into the dispatcher is a `SaveChangesAsync` call.** Any path that needs events
  re-delivered — notably the AC-13b retry, which re-raises `OrderPlaced` for work a handler still
  owes — must perform a save, and must load the aggregate tracked so the `ChangeTracker` holds it.
  The save re-enters the interceptor even when no column changed, because events are collected from
  the `ChangeTracker` rather than from the modified rows. A re-delivery path that forgets the save
  fails silently, which is the same failure mode this ADR rejected option 2 for.
- Handlers run after the commit, so an outbox row written by a handler is written in a second
  transaction rather than the one it describes. `spec.md` §8 raised this as an open question and
  resolved it by default: the dispatch point stays, and roadmap step 5 carries the conflict. If
  step 5 needs atomicity it reverses this decision, and this ADR is superseded rather than amended.
- The Orders module registers no handler for its own events by decision, so the interceptor is
  evidenced by the shared kernel's own tests, not by the example module.

## Links

- Spec: [[../spec.md]] §5 AC-13, AC-13b; §8 open question 1
- SAD: [[../sad.md]] §4
- Related ADR: [[0005-carry-order-lines-on-order-placed-only]]
