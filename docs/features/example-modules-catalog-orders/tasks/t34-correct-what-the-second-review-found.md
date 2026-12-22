---
id: T34
title: "Correct the documents and comments the second review names"
layer: "docs"
deps: ["T30", "T31", "T32", "T33"]
blocks: []
acs: ["AC-02", "AC-07", "AC-13b", "AC-14", "AC-16"]
files_hint: ["docs/features/example-modules-catalog-orders/spec.md", "docs/features/example-modules-catalog-orders/sad.md", "docs/features/example-modules-catalog-orders/contracts/openapi.yaml", "docs/features/example-modules-catalog-orders/contracts/events.md", "README.md", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.ApiTests/OrdersSurfaceTests.cs", "src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/ModuleEvents.cs"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T34 — Correct the documents and comments the second review names

Follow-up to the second review of 2026-12-22: [review-2026-12-22-2.md](../_review/review-2026-12-22-2.md).

## Findings to resolve

### F23 — [stage-1] Two documents describe one scope for each event

- **Where:** `docs/features/example-modules-catalog-orders/contracts/events.md:29-30`, `sad.md:190`
- **Touches:** AC-13b; ADR-0002
- **Severity:** should-fix. Confirmed.
- **Problem:** Both say that the reader opens one scope and calls every handler in it. The code and ADR-0002 give each handler its own scope.
- **Fix:** Write that the reader opens a new scope for each handler.
- **Verdict:** Fix now.

### F24 — [stage-1] The contract and the spec omit the new 400 cases

- **Where:** `contracts/openapi.yaml:82-95`, `:288-296`, `:517`; `spec.md:204-210`, `:257-263`
- **Touches:** AC-02, AC-07
- **Severity:** minor. Confirmed at runtime.
- **Problem:** Adding a product also refuses a missing price and a NUL character. Placing an order also refuses a null line. Neither 400 description says so. A missing price answers with the keys `$` and `request`, and no `Price` key. The schema cites AC-02 for the NUL rule, and AC-02 does not hold it.
- **Fix:** Add the cases to both descriptions, to AC-02 and to AC-07. Add a `cannotBeBound` example to `addProduct`.
- **Verdict:** Fix now.

### F25 — [stage-1] The SAD and the contract omit the 4xx exception of ADR-0004

- **Where:** `sad.md:204`, `:690`, `:711`; `contracts/openapi.yaml:82`, `:288`
- **Touches:** AC-16; ADR-0004
- **Severity:** minor. Confirmed.
- **Problem:** The SAD says that every unhandled exception answers 500 and is logged in full. A `BadHttpRequestException` keeps its own status and logs one information entry. Neither POST operation publishes a 413 response.
- **Fix:** State the exception in the three SAD lines. Add a 413 response with the fixed body to both POST operations.
- **Verdict:** Fix now.

### F26 — [stage-1] A renumbered comment misstates AC-14

- **Where:** `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.ApiTests/OrdersSurfaceTests.cs:12-13`
- **Touches:** AC-14; remainder of F19
- **Severity:** minor. Confirmed.
- **Problem:** It says that AC-14 is about the Orders controller and nothing else. AC-14 covers the Catalog too.
- **Fix:** Say that AC-14 opens both example modules, and that these tests pin the Orders half.
- **Verdict:** Fix now.

### F27 — [stage-1] Two documents give the old place or purpose of the latency suite

- **Where:** `sad.md:784-789`, `README.md:67`
- **Touches:** spec §6; remainder of F22
- **Severity:** minor. Confirmed.
- **Problem:** QS-4 says that the module integration suites publish the figures. The README calls `Host.Tests` only the skeleton smoke test.
- **Fix:** Name `tests/ModularMonolith.Host.Tests/ExampleModulesPerformanceTests.cs` in QS-4. Use the wording of `AGENTS.md` in the README.
- **Verdict:** Fix now.

### F29 — [stage-2] A module-event handler registered by hand never runs, without a signal

- **Where:** `src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Messaging/ModuleEventReader.cs:40`
- **Touches:** ADR-0002
- **Severity:** minor. Confirmed at runtime.
- **Problem:** The reader follows only `ModuleEventHandlerRegistration`, which the assembly scan writes. The old reader also found a handler registered with `AddTransient`. The scan skips open generic handlers.
- **Fix:** Owner's choice: state on `IModuleEventHandler<T>` that only the assembly scan registers a handler. No startup check; the mistake stays silent at runtime.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

### AC-02 (US-01) — error, an invalid product

> **Given** a calling service submitting a product with a blank name, a name longer than 200
> characters, a name that carries a NUL character, no price, or a negative price
> **When** it adds the product
> **Then** the system stores nothing and tells the calling service which field is wrong and what it
> must be
>
> — `spec.md §5, AC-02, verbatim`

### AC-07 (US-04) — error, an invalid order

> **Given** a calling service submitting an order with no lines, more than 100 lines, a null line, a
> line that names no product, a quantity below one or above 10,000, or one product named on two lines
> **When** it places the order
> **Then** the system stores nothing and tells the calling service which part is wrong and what it
> must be
>
> — `spec.md §5, AC-07, verbatim`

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

### AC-14 (US-01) — authorization, none by decision

> **Given** a calling service that presents no credentials
> **When** it uses any capability of the Catalog or of Orders
> **Then** the system serves it exactly as it serves any other caller, because both example modules
> opt out of authentication by a recorded decision; and a module capability that does not opt out
> still refuses an unauthenticated caller, because the skeleton's closed default is unchanged
>
> — `spec.md §5, AC-14, verbatim`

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

- [x] Each statement the review names matches the code, and a search of the repository finds no second copy of it outside the frozen task files.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
