---
status: Accepted
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
---

# 0004 — Fail the request from a host exception handler when a domain-event handler fails

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Project owner. The stop-at-first-failure rule was decided with the requirements; where the failure becomes the answer was chosen during design on 2026-12-22.

## Context

The earlier decision ([orders ADR-0001](../orders/0001-dispatch-domain-events-from-a-savechanges-interceptor.md)) dispatches domain events from a shared-kernel `SaveChangesInterceptor` after the commit. It ran every handler, recorded failures on a scoped result and never threw, and each command handler had to read that result. A later requirement reverses the second half: the first handler that fails stops the rest, the change stays stored, the calling service is told the request failed with no business reason, and the command handler holds no code for the case. The host has no global exception handling today, so an unhandled exception answers with no body.

## Decision drivers

- One plain save in the handler, and no report of failed follow-up work.
- Exemplarity: 0 source files mention the follow-up machinery.
- `.claude/rules/security.md`: no personal data and no caller input in an exception message or a log entry.

## Considered options

1. **Host exception handler** — the interceptor throws `DomainEventDispatchException` out of the save; one exception handler in the shared kernel's `Api` project turns any unhandled exception into a `ProblemDetails` answer.
2. **Pipeline behaviour to `ErrorOr`** — the interceptor throws the same exception; a mediator pipeline behaviour catches it and returns an `Error.Failure` for any response type.

## Decision outcome

**Chosen:** Host exception handler. The interceptor keeps its dispatch point, its deferral while an explicit transaction is open and its clear-before-publish order. It changes in one way: a handler that throws is logged with the event's type name and the handler's type name, and the interceptor then throws `DomainEventDispatchException`, so no later handler and no later event runs. The exception leaves the command handler untouched. One `IExceptionHandler` in `SharedKernel.Api`, registered by the host, answers every unhandled exception with status 500 and a `ProblemDetails` body that carries a fixed code and no exception text. The same handler logs the exception in full on the server, so a failure that must be loud, such as a missing authentication scheme, still names what is missing in the log. One exception to the status, added on 2026-12-22 after review: a `BadHttpRequestException`, such as a body over the size limit, is the caller's fault. It keeps its own 4xx status with the same fixed text, and the handler logs the status and no error.

## Consequences

**Positive**
- A command handler is a load, a transition and a save; it has no dispatch result to take and none to read.
- Every other unexpected failure gets the same safe answer, which the host did not give before.

**Negative**
- The request reports failure although the change is stored, and a retry by the calling service repeats the command. The owner accepted this.
- This outcome is an exception, not an `ErrorOr` value. The logging behaviour catches nothing, so it records no outcome for the request; the exception handler is the one place that logs it.
- A handler that saves twice loses everything after the throwing save.

**Neutral**
- The calling service cannot tell 'stored, follow-up failed' from any other unexpected failure. The answer carries one code for both.
- This supersedes the failure-recording half of [orders ADR-0001](../orders/0001-dispatch-domain-events-from-a-savechanges-interceptor.md). Its dispatch point stands.

## Links

- Related ADR: [ADR-0005](./0005-delete-the-follow-up-machinery.md), [ADR-0009](./0009-publish-the-module-event-from-a-catalog-domain-event-handler.md)
