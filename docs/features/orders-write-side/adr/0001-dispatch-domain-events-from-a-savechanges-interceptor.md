---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-11-28"
feature_size: "L"
ticket: "roadmap step 4 — orders-write-side"
---

# 0001 — Dispatch domain events from a shared-kernel SaveChanges interceptor

- **Status:** Accepted in part. The dispatch point stands. Recording a handler's failure is superseded by [`example-modules-catalog-orders` ADR-0004](../../example-modules-catalog-orders/adr/0004-fail-the-request-from-a-host-exception-handler-when-a-domain-event-handler-fails.md) on 2026-12-22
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
3. **A shared base unit-of-work class that every module's unit of work derives from** — the base
   calls the context's `SaveChangesAsync`, then dispatches from the `ChangeTracker`. Option 2's
   legibility without option 2's repetition. **This is prior art, not a hypothetical:** an existing
   production service built on this same layering does exactly this. It dispatches at the same
   point this ADR chooses — after the save, inside the same call — **but only when that save is the
   outermost unit**; see the caveat below.

## Decision outcome

**Chosen: option 1, the shared-kernel interceptor.** The deciding driver is exemplarity read
honestly. Option 2 is the more *legible* of the two — a module author sees fifteen lines in their
own context and understands the whole chain — but legibility that depends on remembering is not a
convention, it is a habit. A module whose author omits the override gets silence: events accumulate,
no handler runs, and no test in that module goes red, because nothing asserts on a mechanism the
module never wired. Option 1 cannot be forgotten, and the `ChangeTracker` is in any case the only
place that knows which aggregates took part in the unit of work.

**Option 3 is the closest call, and it loses on a smaller margin.** It narrows option 2's failure
mode — a module author forgets to *derive*, rather than forgets to *override* — but it does not
close it, and it costs more here than elsewhere: this repository's `OrdersDbContext` implements
`IUnitOfWork` directly and there is no base unit-of-work class to extend, so option 3 means
introducing one and routing every module through it. That is a larger shared-kernel change than an
interceptor registered in a call every module already makes. The prior art is nonetheless the best
evidence this ADR has that the dispatch point is workable: a service carrying real traffic on this
layering dispatches at it.

**That prior art also carries a trap this repository can walk into.** Its base unit of work offers
an explicit-transaction wrapper, and a save made *inside* that wrapper dispatches its handlers
**before** the outer commit — the opposite of what AC-13 requires — and the wrapper's retrying
execution strategy can replay the whole block, running those handlers twice. That service works
around it at the call site, by publishing after the transaction returns rather than from a handler.
The same trap is live here: `SavedChangesAsync` fires when the **save** returns, not when an
enclosing transaction commits, and ADR-0002 lets the placement path wrap its insert in a savepoint.
T2 and T8 carry this as an explicit constraint.

Events are held as `IDomainEvent`, while MediatR needs the closed generic
`DomainEventNotification<TConcreteEvent>`. The interceptor therefore closes the generic at runtime,
per event, with no cache. This ADR originally said it cached the resulting delegate per event type;
it does not, and the claim was dropped at the `review` gate rather than built, because nothing has
measured the reflection as a cost. A dispatch closes one generic method of the interceptor's own
over the event type — one `MakeGenericMethod` and one `Invoke` — against a database round trip and
the handler's own work. Everything inside that method is statically typed: the notification, the
handler list and the `Handle` call. If the p95 budget is ever missed, caching
`(event type → closed MethodInfo)` is the first thing to try — but adding it unmeasured would be
the ceremony this skeleton is meant to avoid.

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
- **Prior art agrees on the point and differs on two mechanics**, both deliberately not copied.
  First, that service's domain events implement the mediator library's notification interface
  *directly*, so its domain layer references the mediator — which `AGENTS.md` rule 8 forbids here
  and an architecture test enforces. This repository wraps instead, in
  `DomainEventNotification<TDomainEvent>`, so the domain stays clean and swapping the library
  touches one file. Second, that service **throws** a dedicated exception type when a handler fails
  after the commit, precisely so a caller cannot mistake it for a failed save. This repository
  reaches the same distinction without an exception: handlers return `ErrorOr`, and AC-13b's
  `Orders.FollowUpIncomplete` says "stored but incomplete" in the answer itself. The problem that
  prior art names is real, and worth knowing it was solved there the other way.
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
