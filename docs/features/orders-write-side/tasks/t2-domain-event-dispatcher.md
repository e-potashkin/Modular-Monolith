---
id: T2
title: "Dispatch domain events from a SaveChanges interceptor"
layer: "infra"
deps: []
blocks: ["T8"]
acs: ["AC-13"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence", "tests/ModularMonolith.SharedKernel.Tests"]
owner: "Eugene Potashkin"
estimate: "L"
context_budget: "M"
status: "done"
step: "COMMIT"
---
# T2 — Dispatch domain events from a SaveChanges interceptor

## Place in the sequence

- **Blocked by:** nothing · **Blocks:** T8 — Place an order retry-safely · **Wave:** 1, it is shared-kernel work with no module dependency.
- **Lane:** own lane. It touches only the shared kernel, so it runs beside T1 and T3.

## Why (user story)

> **As a** skeleton maintainer
> **I want** the shared kernel to hand raised domain events to their handlers once the unit of work
> has committed
> **So that** the abstractions the shared kernel already declares stop being decoration, and step 5
> inherits a translation point rather than building one
>
> — `spec.md §4, US-06, verbatim` · full text: [spec.md](../spec.md)

This task is the whole of that story: the interceptor that collects raised events before the write and publishes them after the commit, plus the failure accumulator the placement path reads.

## Inlined context

> **Domain events** are … dispatched by the shared-kernel interceptor after the unit of work commits, in **one pass** — an event raised by a handler is not dispatched in the same pass. Every handler runs even after one fails; failures are collected and returned, not thrown.
>
> — `sad.md §8, Domain events row, verbatim` · full text: [sad.md](../sad.md)

> `DomainEventDispatchInterceptor.cs` collects on saving, publishes on saved (ADR-0001); `DomainEventDispatchResult.cs` scoped accumulator of handler failures.
>
> — `sad.md §5, internal decomposition, abridged` · full text: [sad.md](../sad.md)

> The dispatcher is entered only through `SaveChangesAsync`, so a retry that re-raised the event without saving would never re-deliver it … The save re-enters the interceptor even when no column changed, because the interceptor collects events from the `ChangeTracker` rather than from the modified rows.
>
> — `sad.md §6, flow 2 commentary, abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** The domain-event dispatcher ships with **no module consuming its own events**. The shared kernel's own tests register handlers, including one that fails, so the mechanism is evidenced even though no module uses it.
>
> — `sad.md §11, risk row, abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** Post-commit dispatch may not survive step 5's outbox, which normally writes its row inside the transaction it describes. Keep the dispatch point, let step 5 carry the conflict.
>
> — `sad.md §11, risk row, abridged` · full text: [sad.md](../sad.md)

> **Prior art, and the two things not to copy from it.** An existing production service on this same layering dispatches at the same point — after the commit, inside the same call. It differs twice, deliberately not followed here: its domain events implement the mediator's notification interface **directly**, so its domain layer references the mediator (rule 8 forbids that here, and an architecture test enforces it — wrap in `DomainEventNotification<TDomainEvent>` instead); and it **throws** a dedicated exception when a handler fails after the commit. Here handlers return `ErrorOr` and the failures are collected, so nothing throws.
>
> — `adr/0001…, considered options 3 + consequences, abridged` · full text: [adr/](../adr/)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-13 — US-06 — domain events reach their handlers after the commit

> **Given** a handler registered for a domain event an aggregate raises
> **When** a unit of work that raised that event commits successfully
> **Then** the shared kernel hands the event to that handler, and a unit of work that did not
> commit hands it to nobody
>
> — `spec.md §5, AC-13, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add `DomainEventDispatchInterceptor` — collect from the `ChangeTracker` on saving, publish on saved — `src/SharedKernel/…Infrastructure/Persistence/DomainEventDispatchInterceptor.cs`
- [ ] Add `DomainEventDispatchResult`, the scoped accumulator of handler failures — same folder
- [ ] Register both from the existing `ModuleDataAccess` call every module already goes through
- [ ] Register the test handlers — at least one that succeeds and one that fails — in the shared kernel's own tests
- [ ] **The interceptor must not dispatch inside someone else's transaction.** `SavedChangesAsync` fires when the save returns, not when an enclosing transaction commits — so a save made inside an explicit transaction or a savepoint publishes **before** the commit, which is exactly what AC-13 forbids, and a retrying execution strategy can replay it and run the handlers twice. Prior art has this defect and works around it at the call site. Either detect `Database.CurrentTransaction` and defer, or state in a comment that no path here opens one — and make T8 honour whichever you choose
- [ ] **Decide and write down when the events are cleared**, because the failure path turns on it. Clearing *before* publishing means a handler failure loses them from the aggregate — which is what AC-13b's `FollowUpPending` mark and T8's explicit re-raise exist to survive. Clearing *after* publishing means a handler that throws leaves them on a tracked aggregate, and the next save delivers them a second time. **Prior art clears before publishing**; pick one, and say in a comment which failure you chose

## Edge cases

| Case | Behaviour |
|---|---|
| The unit of work does not commit | No handler is called at all |
| One handler of three throws | The other two still run; all failures are collected and returned to the caller, never thrown |
| A handler raises an event in turn | Not dispatched in this pass. The dispatcher makes one pass over the committed unit of work's events and no more |
| An aggregate is saved again with no column changed | The interceptor still runs, because it reads the `ChangeTracker`, not the modified rows — this is what makes T8's retry re-deliver |
| The save happens inside an explicit transaction or a savepoint | The handlers run **before** the commit. AC-13 is broken and a rollback after them leaves handlers that acted on state that never landed. See the first checklist item |
| A handler fails and the events were already cleared | They are gone from the aggregate. T8 re-raises them explicitly on the retry, which is why AC-13b needs the order to carry the mark — the aggregate alone cannot remember |
| A handler fails and the events were **not** cleared | The next save on that tracked aggregate publishes them again. Whichever clearing order you choose, one of these two rows is your behaviour; assert it in a test |

## Definition of Done

- [ ] A test registering a handler asserts it receives the event after a committing save
- [ ] A test asserts a rolled-back unit of work hands the event to nobody
- [ ] A test with three handlers, the middle one failing, asserts all three ran and both successes plus the one failure are reported
- [ ] A test asserts an event raised inside a handler is not dispatched in the same pass
- [ ] A test pins the clearing order you chose, so the failure path above is behaviour rather than an accident
- [ ] No file under `…SharedKernel.Domain` references the mediator — the architecture test proves rule 8 still holds
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
