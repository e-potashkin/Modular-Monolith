---
id: T1
title: "Deliver module events through an in-memory event bus with a hosted reader"
layer: "infra"
deps: []
blocks: ["T9", "T13"]
acs: ["AC-13b"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/IntegrationEvents.cs", "src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/ModuleEvents.cs", "src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Messaging", "src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/DependencyInjection.cs", "tests/ModularMonolith.SharedKernel.Tests/Messaging"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T1 — Deliver module events through an in-memory event bus with a hosted reader

## Place in the sequence

- **Blocked by:** nothing · **Blocks:** T9 — Discontinue a product and publish the module event from a domain-event handler · T13 — Cancel the open orders for a discontinued product in one save · **Wave:** 1 — it needs nothing and three later tasks publish or handle a module event through it.
- **Lane:** own lane. It edits files in `SharedKernel.Application/Messaging/` that T3 does not touch.

## Why (user story)

> **As a** skeleton maintainer
> **I want** the follow-up machinery removed and the event bus added
> **So that** the shared kernel, the generator's sample and the rule files describe one simple
> shape
>
> — `spec.md §4, US-09, verbatim` · full text: [spec.md](../spec.md)

This task adds the event bus: the kernel half of «the follow-up machinery removed and the event bus added».

## Inlined context

> Chosen: Reuse `IEventBus`, plain records. `PublishAsync` accepts any module event,
> `IModuleEventHandler<T>` is added, `IIntegrationEvent` is deleted, and a module event is a plain
> record with no marker interface. `IEventBus` and `IModuleEventHandler<T>` live in
> `SharedKernel.Application/Messaging`. A module's `Contracts` project keeps zero project references.
>
> — `adr/0003-reuse-the-kernel-event-bus-for-module-events.md, Decision outcome, abridged` · full text: [adr/0003-reuse-the-kernel-event-bus-for-module-events.md](../adr/0003-reuse-the-kernel-event-bus-for-module-events.md)

> Chosen: Channel plus hosted reader. The implementation lives in the shared kernel's `Infrastructure`
> project: an unbounded channel with one reader, a new scope for each event, and handlers resolved as
> every registered `IModuleEventHandler<T>` for the event's type. A handler that throws is logged with
> the event's type name and the handler's type name, without the event's content, and the reader
> continues with the next handler and the next event.
>
> — `adr/0002-deliver-module-events-through-an-in-memory-channel-and-a-hosted-reader.md, Decision outcome, abridged` · full text: [adr/0002-deliver-module-events-through-an-in-memory-channel-and-a-hosted-reader.md](../adr/0002-deliver-module-events-through-an-in-memory-channel-and-a-hosted-reader.md)

> A module-event handler is registered by the shared kernel from the module assemblies, the same way
> mediator handlers are. A module writes no registration line for it.
>
> — `sad.md §5, tactical decisions, verbatim` · full text: [sad.md](../sad.md)

> **Hard rule:** Logging: identifiers, counts, error codes and type names only; never an error
> description, an event's content or a request payload. New entries: a failed domain-event handler and
> a failed reaction, each with the event's type name and the handler's type name.
>
> — `sad.md §8, row «Logging», abridged` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-13b — domain invariant, the Catalog's change does not wait for Orders

> **Given** a product carried by open orders
> **When** the calling service discontinues it and the Orders module's reaction fails or the
> process stops before the reaction runs
> **Then** the product is still discontinued, the calling service was told the discontinuation
> succeeded, every one of the open orders stays open, the failure is logged, and nothing repairs
> them later. The reaction cancels all the open orders that carry the product with one plain save,
> or none of them. The
> owner accepted both losses: the event bus delivers a module event after the publishing request
> has answered, so neither a reaction that fails nor a process that stops can reach the calling
> service
>
> — `spec.md §5, AC-13b, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Change `IEventBus.PublishAsync<T>` to accept any class `T` and delete `IIntegrationEvent` — `src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/IntegrationEvents.cs` (rename the file to match its content)
- [x] Add `IModuleEventHandler<T>` with one method `HandleAsync(T moduleEvent, CancellationToken)` — `src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/`
- [x] Add the in-memory bus: an unbounded channel with one reader; `PublishAsync` writes and returns — `src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Messaging/`
- [x] Add the hosted reader: for each event open a new scope, resolve every `IModuleEventHandler<T>` for the event's runtime type, call each one — `src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Messaging/`
- [x] Catch a handler failure in the reader. Log the event's type name and the handler's type name with a source-generated log message. Continue with the next handler and the next event
- [x] Register the bus as a singleton, the reader as a hosted service, and every `IModuleEventHandler<>` found in the module assemblies — `src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/DependencyInjection.cs`, or the place where the kernel registers mediator handlers from module assemblies
- [x] Write the tests — `tests/ModularMonolith.SharedKernel.Tests/Messaging/`

## Edge cases

| Case | Behaviour |
|---|---|
| An event has no registered handler | The reader drops it and logs nothing at error level |
| A handler throws | One error entry with the event type name and the handler type name; the next handler and the next event still run |
| Two handlers for one event type | Both run, each in the same new scope for that event |
| The host stops with events still in the channel | The events are lost; no error is raised (accepted, ADR-0002) |
| `PublishAsync` from a non-HTTP publisher | Works; the bus does not read `HttpContext` |

## Definition of Done

- [x] a test publishes an event and a handler receives it within 5 s
- [x] a test proves `PublishAsync` returns while a handler is still blocked
- [x] a test proves a throwing handler does not stop the next handler or the next event, and the log entry holds the two type names and no event content
- [x] no source file under `src/` mentions `IIntegrationEvent`
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
