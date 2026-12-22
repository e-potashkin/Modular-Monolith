---
id: T3
title: "Stop domain-event dispatch at the first failure and delete the follow-up machinery from the kernel"
layer: "infra"
deps: []
blocks: ["T4", "T10", "T14", "T15"]
acs: ["AC-16", "AC-16b"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/DomainEventDispatch.cs", "src/SharedKernel/ModularMonolith.SharedKernel.Application/Persistence/UnitOfWorkExtensions.cs", "src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs", "src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchResult.cs", "src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/ModuleDataAccess.cs", "tests/ModularMonolith.SharedKernel.Tests/Persistence", "tests/ModularMonolith.ArchitectureTests/ModuleBoundaryRules.cs", "tests/ModularMonolith.ArchitectureTests/ModuleBoundaryTests.cs", "src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands", "src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Errors/OrderErrors.cs", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.ApiTests/OrdersApiHost.cs"]
owner: "Eugene Potashkin"
estimate: "L"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T3 — Stop domain-event dispatch at the first failure and delete the follow-up machinery from the kernel

## Place in the sequence

- **Blocked by:** nothing · **Blocks:** T4 — Scaffold the Catalog module and model the Product aggregate · T10 — Remove the caller reference, the follow-up mark and the concurrency token from Orders · T14 — Forbid cycles among module contract dependencies in the boundary suite · T15 — Rewrite the generator's sample to the flat shape · **Wave:** 1 — it needs nothing. Every module task waits for it, because the deleted kernel types are in every command handler today.
- **Lane:** compile-coupled change, folded into one task: deleting `IDomainEventDispatchResult` breaks the three Orders command handlers and rule R7 at compile time, so the kernel, R7 and the handlers change in one commit. T14 shares `ModuleBoundaryRules.cs` and `ModuleBoundaryTests.cs` and runs after it.

## Why (user story)

> **As a** skeleton maintainer
> **I want** the follow-up machinery removed and the event bus added
> **So that** the shared kernel, the generator's sample and the rule files describe one simple
> shape
>
> — `spec.md §4, US-09, verbatim` · full text: [spec.md](../spec.md)

This task removes the follow-up machinery from the kernel and makes a failing domain-event handler fail the request.

## Inlined context

> Chosen: Host exception handler. The interceptor keeps its dispatch point, its deferral while an
> explicit transaction is open and its clear-before-publish order. It changes in one way: a handler
> that throws is logged with the event's type name and the handler's type name, and the interceptor
> then throws `DomainEventDispatchException`, so no later handler and no later event runs. One
> `IExceptionHandler` in `SharedKernel.Api`, registered by the host, answers every unhandled exception
> with status 500 and a `ProblemDetails` body that carries a fixed code and no exception text. The
> same handler logs the exception in full on the server.
>
> — `adr/0004-fail-the-request-from-a-host-exception-handler-when-a-domain-event-handler-fails.md, Decision outcome, abridged` · full text: [adr/0004-fail-the-request-from-a-host-exception-handler-when-a-domain-event-handler-fails.md](../adr/0004-fail-the-request-from-a-host-exception-handler-when-a-domain-event-handler-fails.md)

> Chosen: Delete it everywhere — remove `IDomainEventDispatchResult`, its implementation,
> `SaveReportingFollowUpFailureAsync`, the follow-up mark, the re-raise, their errors, boundary rule
> R7 and its tests. Boundary rule R7 and its fixtures go in the same change, because a rule about a
> type that no longer exists cannot be kept.
>
> — `adr/0005-delete-the-follow-up-machinery.md, Decision outcome, abridged` · full text: [adr/0005-delete-the-follow-up-machinery.md](../adr/0005-delete-the-follow-up-machinery.md)

> `DomainEventDispatchException` lives in `SharedKernel.Application`, so the interceptor in
> `Infrastructure` throws it and the exception handler in `Api` can name it.
>
> — `sad.md §5, tactical decisions, verbatim` · full text: [sad.md](../sad.md)

> Store the change with one plain save; committed. Dispatch the raised domain events, one handler
> after another. A handler fails → stop: a handler or an event still waiting does not run; log the
> event type name and the handler type name, with no event content; raise the dispatch exception — the
> command handler holds no code for it; answer «request failed, with a fixed code and no business
> reason». The change stays stored and nothing delivers the event again.
>
> — `sad.md §6, «Cross-cutting: a domain-event handler fails after the commit», abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** Logging: identifiers, counts, error codes and type names only; never an error
> description, an event's content or a request payload. New entries: a failed domain-event handler and
> a failed reaction, each with the event's type name and the handler's type name.
>
> — `sad.md §8, row «Logging», abridged` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes. `Order.FollowUpPending` and its column stay until T10, because removing a mapped property changes the model and the migration.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-16 — a failing domain-event handler fails the request

> **Given** a command whose change raises a domain event, and a handler for that event that fails
> **When** the calling service issues the command
> **Then** the change stays stored, the calling service is told the request failed, the failure is
> logged with the event's name and no personal data, and nothing delivers the event again. The
> first handler that fails stops the rest: a handler or an event still waiting behind it does not
> run. The calling service learns that the request failed and is given no business reason, and the
> command handler holds no code for this case (decided in `clarify` on 2026-12-22; it reverses the
> skeleton's earlier choice to run every handler, and `design` records that). The
> Catalog handler that publishes the module event is such a handler: when it fails, the product
> stays discontinued, the request reports failure, and Orders is never told
>
> — `spec.md §5, AC-16, verbatim` · full text: [spec.md](../spec.md)

### AC-16b — the follow-up machinery is gone everywhere

> **Given** the repository after this feature
> **When** a skeleton maintainer searches the modules, the shared kernel, the generator's sample
> and the rule files
> **Then** they find no follow-up report on the save, no dispatch result, no follow-up mark, no
> re-raise, no caller reference and no concurrency token, and the boundary rule that required a
> handler to take the dispatch result is removed together with its test. The rule files no longer
> contradict the modules: they describe a factory that checks nothing, a transition method whose
> reason the handler returns, a service contract or a module event between modules, and integration
> events for service-to-service messaging only. The same search covers the rule files literally:
> `AGENTS.md`, `system-design.md`, `security.md`, `testing.md`, `database.md` and `performance.md`
> no longer mention a concurrency token, a handler for its failure, a caller reference, or a rule
> that a retried command must be safe to repeat
>
> — `spec.md §5, AC-16b, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Add `DomainEventDispatchException` — `src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/`
- [x] Change the interceptor: on the first handler failure log the event type name and the handler type name, then throw `DomainEventDispatchException`. Keep the dispatch point, the deferral inside an explicit transaction and the clear-before-publish order — `src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs`
- [x] Delete `IDomainEventDispatchResult`, `DomainEventHandlerFailure`, `DomainEventDispatchResult`, `UnitOfWorkExtensions` and their registration — `src/SharedKernel/ModularMonolith.SharedKernel.Application/`, `src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/`
- [x] Delete rule R7, its fixtures and its tests — `tests/ModularMonolith.ArchitectureTests/ModuleBoundaryRules.cs`, `ModuleBoundaryTests.cs`
- [x] In the three Orders command handlers remove the `IDomainEventDispatchResult` parameter, call `unitOfWork.SaveChangesAsync`, and delete the follow-up branches, the follow-up mark calls and the re-raise call — `src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/`
- [x] Delete the follow-up errors — `src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Errors/OrderErrors.cs`
- [x] Rewrite the kernel tests for the new behaviour and delete `SaveReportingFollowUpFailureTests` — `tests/ModularMonolith.SharedKernel.Tests/Persistence/`
- [x] Delete or rewrite the Orders tests that assert a follow-up report — `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/`, `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests/`, `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.ApiTests/OrdersApiHost.cs`
- [x] Leave the caller reference, its recovery and the concurrency catch in place; T10 removes them. Start from a clean tree: the uncommitted Orders handler edits must be committed or discarded first

## Edge cases

| Case | Behaviour |
|---|---|
| Two handlers for one event, the first throws | The second does not run; `DomainEventDispatchException` leaves the save |
| Two events raised, the handler of the first throws | The second event is not dispatched |
| A save inside an explicit transaction | Unchanged: dispatch is deferred; the first save outside the transaction delivers |
| A handler throws | The change is already committed and stays stored; nothing dispatches the event again |
| The generator's sample still uses the deleted types | Expected until T15. The template is not part of the solution build |

## Definition of Done

- [x] a kernel test proves the first failing handler stops later handlers and later events, and the save throws `DomainEventDispatchException`
- [x] a kernel test proves the change is committed when the exception leaves the save
- [x] a test proves the log entry holds the event type name and the handler type name and no event content
- [x] `grep -rn 'IDomainEventDispatchResult\|SaveReportingFollowUpFailure' src tests` finds nothing
- [x] the boundary suite passes without rule R7
- [x] `dotnet test --solution ModularMonolith.slnx` passes
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
