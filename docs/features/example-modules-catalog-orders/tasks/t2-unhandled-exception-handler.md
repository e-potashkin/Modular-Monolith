---
id: T2
title: "Answer every unhandled exception with one fixed 500 body"
layer: "ports"
deps: []
blocks: ["T9", "T15"]
acs: ["AC-16", "AC-14"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Api/ErrorHandling", "src/Host/ModularMonolith.Host/DependencyInjection.cs", "src/Host/ModularMonolith.Host/Program.cs", "tests/ModularMonolith.Host.Tests", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.ApiTests/ClosedByDefaultTests.cs"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T2 — Answer every unhandled exception with one fixed 500 body

## Place in the sequence

- **Blocked by:** nothing · **Blocks:** T9 — Discontinue a product and publish the module event from a domain-event handler · T15 — Rewrite the generator's sample to the flat shape · **Wave:** 1 — it needs nothing; T9 and T15 need the fixed answer.
- **Lane:** own lane. It shares no file with T1 or T3.

## Why (user story)

> **As a** skeleton maintainer
> **I want** the follow-up machinery removed and the event bus added
> **So that** the shared kernel, the generator's sample and the rule files describe one simple
> shape
>
> — `spec.md §4, US-09, verbatim` · full text: [spec.md](../spec.md)

This task makes the request report failure with no business reason, without any code in a command handler.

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

> **Hard rule:** Any unhandled exception, including a failed domain-event dispatch, is answered by one
> handler with status 500, a fixed code and no exception text. That handler logs the exception in full
> on the server.
>
> — `sad.md §8, row «Error handling», abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** The new handler for unhandled exceptions changes the answer of every unexpected
> failure, and a mistake in it could put exception text in a response. Mitigation: a test asserts the
> answer carries the fixed code and no exception message.
>
> — `sad.md §11, risk row 2, abridged` · full text: [sad.md](../sad.md)

> With no authentication scheme, a closed endpoint raises an exception that names what is missing. The
> new exception handler answers it with the fixed 500 body, so the name is in the log only, and a test
> that expects the exception to escape must change. `tasks` updates the closed-default test to assert
> the 500 answer and the log entry. The closed default itself is untouched.
>
> — `sad.md §11, risk row 4, abridged` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

- Every operation → `500` `ProblemDetails` · `title`: "An unexpected error occurred." · `status`: 500 · `code`: `Server.UnexpectedFailure`.
- The body carries no exception text, no stack trace and no exception type name.

— `contracts/openapi.yaml, components.responses.UnexpectedFailure, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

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

### AC-14 — authorization, none by decision

> **Given** a calling service that presents no credentials
> **When** it uses any capability of the Catalog or of Orders
> **Then** the system serves it exactly as it serves any other caller, because both example modules
> opt out of authentication by a recorded decision; and a module capability that does not opt out
> still refuses an unauthenticated caller, because the skeleton's closed default is unchanged
>
> — `spec.md §5, AC-14, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Add one `IExceptionHandler` that writes the fixed `ProblemDetails` body and logs the exception in full — `src/SharedKernel/ModularMonolith.SharedKernel.Api/ErrorHandling/`
- [x] Register the handler and `UseExceptionHandler` in the host pipeline — `src/Host/ModularMonolith.Host/DependencyInjection.cs`, `Program.cs`
- [x] Add a host test: an endpoint that throws answers 500 with the fixed code, and the body does not contain the exception message — `tests/ModularMonolith.Host.Tests/`
- [x] Find every test that expects the missing-scheme exception to escape (`Throws<InvalidOperationException>` in `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.ApiTests/ClosedByDefaultTests.cs`). Where the test host runs the new handler, assert the 500 answer and the log entry that names the missing scheme
- [x] Do not add an authentication scheme and do not add `[AllowAnonymous]` to make a test pass

## Edge cases

| Case | Behaviour |
|---|---|
| The exception message holds caller input | The response does not contain it; only the server log does |
| A closed endpoint with no authentication scheme registered | 500 with the fixed body; the log entry names the missing scheme |
| An `ErrorOr` error returned by a handler | Unchanged: `ApiController` still maps it; the exception handler does not run |
| The response has already started | The handler does not write a second body |

## Definition of Done

- [x] a host test asserts status 500, `code` = `Server.UnexpectedFailure` and a body without the exception message
- [x] a test asserts the full exception is logged on the server
- [x] the closed-default test passes without a new authentication scheme and without a new `[AllowAnonymous]`
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
