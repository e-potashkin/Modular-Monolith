---
id: T23
title: "Keep the 4xx status of a request the server refuses to read"
layer: "ports"
deps: []
blocks: ["T29"]
acs: ["AC-16"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Api/ErrorHandling/UnhandledExceptionHandler.cs", "tests/ModularMonolith.Host.Tests/UnhandledExceptionTests.cs"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T23 — Keep the 4xx status of a request the server refuses to read

Follow-up to the review of 2026-12-22: [review-2026-12-22.md](../_review/review-2026-12-22.md).

## Findings to resolve

### F11 — [stage-2] An oversized request body answers 500 instead of 413

- **Where:** `src/SharedKernel/ModularMonolith.SharedKernel.Api/ErrorHandling/UnhandledExceptionHandler.cs:30-39`
- **Touches:** ADR-0004
- **Severity:** minor. Confirmed at runtime.
- **Problem:** The handler replaces the status that `BadHttpRequestException` carries, and logs an error with a stack trace.
- **Fix:** Owner's choice: keep the exception's own status and log at a lower level. The body stays fixed. Amend ADR-0004 to record this exception.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

### AC-16 (US-09) — a failing domain-event handler fails the request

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
> — `spec.md §5, AC-16, verbatim`

## Definition of Done

- [x] A BadHttpRequestException with status 413 answers 413 with the fixed text and logs no error; every other exception still answers 500; ADR-0004 records the exception.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
