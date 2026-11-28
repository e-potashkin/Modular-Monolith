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
status: "todo"
step: ""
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
- [ ] Clear the aggregate's raised events after one pass, so a second save does not re-publish them

## Edge cases

| Case | Behaviour |
|---|---|
| The unit of work does not commit | No handler is called at all |
| One handler of three throws | The other two still run; all failures are collected and returned to the caller, never thrown |
| A handler raises an event in turn | Not dispatched in this pass. The dispatcher makes one pass over the committed unit of work's events and no more |
| An aggregate is saved again with no column changed | The interceptor still runs, because it reads the `ChangeTracker`, not the modified rows — this is what makes T8's retry re-deliver |

## Definition of Done

- [ ] A test registering a handler asserts it receives the event after a committing save
- [ ] A test asserts a rolled-back unit of work hands the event to nobody
- [ ] A test with three handlers, the middle one failing, asserts all three ran and both successes plus the one failure are reported
- [ ] A test asserts an event raised inside a handler is not dispatched in the same pass
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
