---
id: T22
title: "Run each module-event handler in a scope of its own"
layer: "infra"
deps: []
blocks: ["T29"]
acs: ["AC-13b"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Application/DependencyInjection.cs", "src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Messaging/ModuleEventReader.cs", "tests/ModularMonolith.SharedKernel.Tests/Messaging/InMemoryEventBusTests.cs", "tests/ModularMonolith.Host.Tests/ExampleModulesTests.cs"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T22 — Run each module-event handler in a scope of its own

Follow-up to the review of 2026-12-22: [review-2026-12-22.md](../_review/review-2026-12-22.md).

## Findings to resolve

### F4 — [stage-2] The event reader isolates failures less than ADR-0002 says

- **Where:** `src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Messaging/ModuleEventReader.cs:43-55`
- **Touches:** ADR-0002
- **Severity:** should-fix. Constructor and disposal cases confirmed by a script; shared-context case inferred.
- **Problem:** A handler whose constructor throws blocks every handler of that event. A scoped dependency that throws on disposal stops the host. Handlers of one event share a `DbContext`.
- **Fix:** Owner's choice: resolve, run and dispose each handler in its own scope, and log any failure. Test the constructor case and the disposal case.
- **Verdict:** Fix now.

### F16 — [stage-2] A bus test depends on a 200 ms timer

- **Where:** `tests/ModularMonolith.SharedKernel.Tests/Messaging/InMemoryEventBusTests.cs:175`
- **Touches:** n/a
- **Severity:** minor. Inferred.
- **Problem:** A slow machine can deliver the waiting event before the stop, and the test then fails falsely.
- **Fix:** Hold the first handler on a signal that the test releases after the stop begins.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

### AC-13b (US-07) — domain invariant, the Catalog's change does not wait for Orders

> **Given** a product carried by open orders
> **When** the calling service discontinues it and the Orders module's reaction fails or the
> process stops before the reaction runs
> **Then** the product is still discontinued, the calling service was told the discontinuation
> succeeded, every one of the open orders stays open, the failure is logged, and nothing repairs
> them later. The reaction cancels all the open orders that carry the product with one plain save,
> or none of them. The
> owner accepted both losses: the publishing request does not wait for the reaction to a module
> event, so neither a reaction that fails nor a process that stops can reach the calling
> service
>
> — `spec.md §5, AC-13b, verbatim`

## Definition of Done

- [x] A handler that cannot be built and a scoped service that throws on disposal each log one failure, and the next handler and the next event still run; the stop test waits on a signal and not on a timer.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
