---
id: T29
title: "Correct the documents and comments the code outgrew"
layer: "docs"
deps: ["T21", "T22", "T23", "T24", "T25", "T26", "T27", "T28"]
blocks: []
acs: ["AC-10", "AC-14", "AC-15"]
files_hint: ["README.md", "AGENTS.md", "docs/features/orders-write-side/adr/", "docs/features/example-modules-catalog-orders/"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T29 — Correct the documents and comments the code outgrew

Follow-up to the review of 2026-12-22: [review-2026-12-22.md](../_review/review-2026-12-22.md).

## Findings to resolve

### F10 — [stage-2] The root README describes the state before this feature

- **Where:** `README.md:6-8`, `:31`, `:82`, `:109`
- **Touches:** spec §2
- **Severity:** should-fix. Confirmed.
- **Problem:** It says that one module exists, that the generator writes a migration, that modules use an integration event, and that one endpoint opts out of authentication.
- **Fix:** Correct the four statements to match `AGENTS.md`.
- **Verdict:** Fix now.

### F13 — [stage-1] ADR-0001 and the placement handler disagree about an absent verdict

- **Where:** `src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder/PlaceOrderCommandHandler.cs:25-32`
- **Touches:** AC-08; ADR-0001 line 49
- **Severity:** minor. Confirmed; not reachable with today's Catalog.
- **Problem:** The ADR says an absent identifier counts as not held. The handler would throw. `IProductCatalog` promises one verdict for each identifier, so the case cannot occur.
- **Fix:** Correct the ADR line. The handler does not change.
- **Verdict:** Fix now.

### F15 — [stage-2] Superseded decisions still say Accepted

- **Where:** `docs/features/orders-write-side/adr/0002-key-retry-safety-on-a-unique-caller-reference.md:2`, `docs/features/orders-write-side/adr/0003-refuse-the-losing-transition-with-xmin.md:2`
- **Touches:** n/a
- **Severity:** minor. Confirmed.
- **Problem:** This feature's ADR-0006 and ADR-0007 supersede them. ADR-0004 supersedes half of the old ADR-0001.
- **Fix:** Mark 0002 and 0003 Superseded with links. Add a partial note to 0001.
- **Verdict:** Fix now.

### F18 — [stage-2] `verify-migration.sh` cites a document that disagrees with it

- **Where:** `.template/module/verify/verify-migration.sh:4`, `:106`, `:112-113`
- **Touches:** n/a
- **Severity:** minor. Confirmed.
- **Problem:** The script checks `Name` and `IsClosed`. `docs/features/module-generator/data-model.md` still lists `Reference`.
- **Fix:** Name the sample entity as the source in the script.
- **Verdict:** Fix now.

### F19 — [stage-2] Orders test comments cite criteria from the old spec

- **Where:** `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests/PlaceOrderCommandValidatorTests.cs:25`, `:81`, `:84`; `ModularMonolith.Modules.Orders.ApiTests/OrdersEndpointTests.cs:45`, `:48`, `:73`, `:216`, `OrdersSurfaceTests.cs:13`, `OrdersControllerTests.cs:14`, `ClosedByDefaultTests.cs:18`; `ModularMonolith.Modules.Orders.IntegrationTests/PlaceOrderEndToEndTests.cs:10`, `GetOrderQueryTests.cs:14`, `DomainEventDispatchAfterRealCommitTests.cs:12`
- **Touches:** AC-07, AC-14
- **Severity:** minor. Confirmed.
- **Problem:** AC-03 and AC-02b no longer exist. AC-02 and AC-10 now mean something else. Two comments cite task numbers.
- **Fix:** Renumber to this spec, and describe the behaviour instead of the task.
- **Verdict:** Fix now.

### F20 — [stage-2] Dead parameter `minimumLogLevel`

- **Where:** `src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/OrdersHttpHost.cs:38-47`
- **Touches:** n/a
- **Severity:** minor. Confirmed.
- **Problem:** Its only caller passes nothing. The suite that used it is deleted.
- **Fix:** Delete the parameter and its comment.
- **Verdict:** Fix now.

### F21 — [stage-1] The cancel command's summary contradicts the rule

- **Where:** `src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/CancelOrder/CancelOrderCommand.cs:3`
- **Touches:** AC-10
- **Severity:** minor. Confirmed.
- **Problem:** It says "not yet cancelled". The aggregate refuses a confirmed order too.
- **Fix:** Say "Cancels an open order."
- **Verdict:** Fix now.

### F22 — [stage-1] Documents place the latency tests in the wrong suite

- **Where:** `docs/features/example-modules-catalog-orders/spec.md:420-422`, `test-plan.md:204`, `tasks/t17-round-trips-and-latency.md:92-93`, `AGENTS.md` (Layout)
- **Touches:** spec §6
- **Severity:** minor. Confirmed.
- **Problem:** The tests are in `tests/ModularMonolith.Host.Tests/ExampleModulesPerformanceTests.cs`, for a sound reason: placement includes the Catalog's real read. `AGENTS.md` still calls that project only a smoke test.
- **Fix:** Correct the documents. The code does not change.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

### AC-10 (US-05) — domain invariant, confirmed and cancelled are final

> **Given** an order that is confirmed or cancelled
> **When** the calling service confirms it or cancels it
> **Then** the system changes nothing and tells the calling service that the order cannot make that
> move from its current state
>
> — `spec.md §5, AC-10, verbatim`

### AC-14 (US-01) — authorization, none by decision

> **Given** a calling service that presents no credentials
> **When** it uses any capability of the Catalog or of Orders
> **Then** the system serves it exactly as it serves any other caller, because both example modules
> opt out of authentication by a recorded decision; and a module capability that does not opt out
> still refuses an unauthenticated caller, because the skeleton's closed default is unchanged
>
> — `spec.md §5, AC-14, verbatim`

### AC-15 (US-08) — the modules teach the simple shape

> **Given** a module author reading either example module
> **When** they open any command handler and the aggregate it changes
> **Then** they find the whole use case in one method with no handler base class, one plain save,
> no report of failed follow-up work and no handling of a concurrency failure. One step lives
> outside the command handler, and it is stated rather than hidden: discontinuing a product stores
> the change in the handler, and a domain-event handler beside it publishes the module event. The
> aggregate is
> built through one factory and changed only through transition methods; and the conventions table
> in the repository's rule set names where each of these is shown
>
> — `spec.md §5, AC-15, verbatim`

## Definition of Done

- [x] Each statement the review names matches the code, and a search of the repository finds no second copy of it.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
