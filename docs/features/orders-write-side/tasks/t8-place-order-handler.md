---
id: T8
title: "Place an order retry-safely, with the module's error catalog"
layer: "app"
deps: ["T1", "T2", "T5", "T6", "T7"]
blocks: ["T9", "T10", "T11", "T12", "T13"]
acs: ["AC-01", "AC-04", "AC-04b", "AC-04c", "AC-11", "AC-13b"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Application", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests"]
owner: "Eugene Potashkin"
estimate: "L"
context_budget: "L"   # justified: the retry, the race backstop and the post-commit failure are one indivisible path — splitting them leaves a handler that cannot be committed green
status: "done"
step: "COMMIT"
---
# T8 — Place an order retry-safely, with the module's error catalog

## Place in the sequence

- **Blocked by:** T1 — shared queryables · T2 — dispatcher · T5 — unique index · T6 — order lines · T7 — validator · **Blocks:** T9, T10, T11, T12, T13 · **Wave:** 4. It is the convergence point of the whole graph.
- **Lane:** own lane. It also carries `OrderErrors`, the catalog T9 and T10 consume — folded here per the contract-task rule, because a standalone catalog task has nothing to assert.

## Why (user story)

> **As a** calling service
> **I want** a repeat of a placement I already sent to yield the same order and report success
> **So that** a timeout on my side costs me a duplicate order rather than nothing
>
> — `spec.md §4, US-02, verbatim` · full text: [spec.md](../spec.md)

This task is the retry-safe placement itself: check-before-execute, the unique-index backstop when two attempts race, and the unfinished-follow-up mark when a handler fails after the commit.

## Inlined context

> `alt` an order with that reference already exists → compare the requested lines with the stored lines → same contents, so the identifier recorded the first time; different contents means a refusal instead, naming the reused reference. `else` no order with that reference → build the order through its factory, raising `OrderPlaced` → save → `alt` another attempt took the reference in between → the unique index refuses the insert → read that order again **on a clean transaction** → the same identifier, reported incomplete when the winner has already recorded owed follow-up work, and agreeing otherwise. *Quoted before the `review` gate amended flow 1; `sad.md` §6 carries the current form.*
>
> — `sad.md §6, flow 1, abridged` · full text: [sad.md](../sad.md)

> The commit happened; the order now exists and cannot be rolled back. Every handler runs even after one of them fails. The collected failures come back, the order is left marked as owing follow-up work, and the answer reports failure naming the order as stored but incomplete. A retry re-raises the event and **saves** — the save is what re-enters the dispatcher, there is no other way in — and the retry loads **tracked** for that reason.
>
> — `sad.md §6, flow 2 and its commentary, abridged` · full text: [sad.md](../sad.md)

> **ADR-0002, the part a test must not skip:** PostgreSQL aborts the entire transaction on any error, so the re-read cannot run on the same transaction that raised the violation. The insert is therefore wrapped in a savepoint, or the re-read runs on a fresh context. A test that ignores this passes single-threaded and fails under load — the exact failure AC-04b exists to catch.
>
> — `adr/0002-key-retry-safety-on-a-unique-caller-reference.md, decision outcome, verbatim`

> **Resolved open question:** the unfinished-follow-up fact is **optimistic** — `FollowUpPending` is written only when a handler fails after the commit, and cleared when a retry's handlers succeed. The pessimistic variant was refused because clearing it costs a third round trip on every successful placement.
>
> — `data-model.md §Entities + _audit/data-model-2026-11-28.md, decisions, abridged`

> **Hard rule:** ≤ 2 database round trips per order command — the check-before-execute read and the write. The commit, and any work a handler does after it, fall outside the budget. **It fails the build on a third statement.**
>
> — `spec.md §6, NFR table, verbatim` · full text: [spec.md](../spec.md)

> **Hard rule:** The module declares one static `OrderErrors` catalog — `OrderNotFound`, `StateTransitionNotAllowed`, `ReferenceAlreadyUsed`, `OrderChangedConcurrently`, `FollowUpIncomplete` — and handlers return its values rather than constructing an `Error` at the call site, so one code never gets two descriptions. The module maps no status codes.
>
> — `sad.md §8, Error handling row, verbatim` · full text: [sad.md](../sad.md)

> **Hard rule:** A handler writes one `LogWarning` before returning a business refusal, carrying **identifiers only**: the order identifier and the error code, never the caller reference or the line contents.
>
> — `sad.md §8, Logging row, verbatim` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Column | Type | Constraints | Change |
|---|---|---|---|
| `orders.Reference` | `varchar(64)` | NOT NULL, UNIQUE | read for the check, written on insert; the unique index is the race backstop |
| `orders.Id` / `.PlacedOn` / `.Status` | `uuid` / `timestamptz` / `integer` | NOT NULL | written on insert |
| `orders.FollowUpPending` | `boolean` | NOT NULL DEFAULT false | written `true` on a post-commit handler failure, cleared when a retry succeeds |
| `order_lines.*` | — | — | written with the order in the same batch |

— `data-model.md §Entities, abridged` · full text: [data-model.md](../data-model.md)

## API contract

- `POST /api/v1/orders` → `201 PlaceOrderResponse` with a `Location` header · errors: `409 Orders.ReferenceAlreadyUsed`, `500 Orders.FollowUpIncomplete` (carrying `orderId`).
- **A matching retry answers `201` too**, with the identifier recorded the first time — AC-04 says a retry is invisible to the caller, so a different status would make every retry visible.
- Request fields this task handles: `reference`, `lines[].productId`, `lines[].quantity`.

— `contracts/openapi.yaml, operationId placeOrder, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-01 — US-01 — happy path

> **Given** a calling service
> **When** it places an order carrying at least one order line and a caller reference it has not
> used before
> **Then** the system records the order as placed, with its lines and the moment the system placed
> it, and returns the order's identifier to the calling service
>
> — `spec.md §5, AC-01, verbatim` · full text: [spec.md](../spec.md)

### AC-04 — US-02 — happy path, a retried placement is retry-safe

> **Given** a calling service that already placed an order with a given caller reference
> **When** it places an order again with that same caller reference, and the order it sends holds
> the same lines and quantities as the one already recorded
> **Then** the system records no second order, reports success, and returns the identifier of the
> order it recorded the first time — unless the first attempt left follow-up work unfinished, in
> which case AC-13b applies instead
>
> — `spec.md §5, AC-04, verbatim` · full text: [spec.md](../spec.md)

### AC-04b — US-02 — concurrent retries still yield one order

> **Given** a calling service whose first attempt has not yet completed
> **When** a second attempt carrying the same caller reference arrives at the same time
> *(Amended at the `review` gate, 2026-11-30: both attempts return the same identifier, reporting success unless the storing attempt has already recorded unfinished follow-up work. The text below is the pre-amendment quote.)*
> **Then** exactly one order exists for that reference afterwards, and both attempts report success
> and return the same identifier
>
> — `spec.md §5, AC-04b, verbatim` · full text: [spec.md](../spec.md)

### AC-04c — US-02 — error, a reference reused for a different order

> **Given** a calling service that already placed an order with a given caller reference
> **When** it places an order with that same caller reference but different lines or quantities
> **Then** the system records no second order, refuses the placement, and tells the calling service
> that this reference already names a different order
>
> — `spec.md §5, AC-04c, verbatim` · full text: [spec.md](../spec.md)

### AC-11 — US-01 — cross-context, identifiers this module does not own

> **Given** a calling service placing an order whose order lines name products this
> service does not contain
> **When** the order is placed
> **Then** the system records the order against those identifiers without resolving them, and
> without reading any other module's data
>
> — `spec.md §5, AC-11, verbatim` · full text: [spec.md](../spec.md)

### AC-13b — US-02 — a handler that fails after the commit is not silently lost

> **Given** a calling service placing an order, where the order is stored successfully and a
> handler for one of its domain events then fails
> **When** the calling service is answered, and later retries the same placement
> **Then** the first answer reports failure and names the order as stored but incomplete, the order
> carries the fact that its follow-up work is unfinished, and the retry attempts that work again —
> reporting success with the identifier recorded the first time once the work finishes, and
> reporting failure again while it still fails
>
> — `spec.md §5, AC-13b, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add `OrderErrors`, each code `Orders.<Name>` — `…Orders.Domain/Errors/OrderErrors.cs`. *Superseded in implementation:* the catalog is **Domain**, not Application (`.claude/rules/csharp.md`), and holds seven codes, not five.
- [ ] Write `PlaceOrderCommandHandler`: **tracked** read by reference through `GetTrackingQueryable()` — one read serves the comparison and a retry's re-raise — compare, then insert through the unit of work — `…Orders.Application/Commands/PlaceOrder/PlaceOrderCommandHandler.cs`
- [ ] Compare lines as a product-to-quantity match, order-independent — same file
- [ ] Wrap the insert in a savepoint, or re-read on a fresh context, so the unique violation does not poison the transaction. **This choice is not free: a savepoint is an explicit transaction, and the dispatcher fires when the save returns, not when that transaction commits** — so the savepoint route publishes `OrderPlaced` before the commit and breaks AC-13. Prefer the fresh-context re-read, or make T2 defer while a transaction is open
- [ ] On collected handler failures after the commit: mark the order, save, return `Orders.FollowUpIncomplete` carrying the order identifier
- [ ] On a retry of an order whose follow-up is pending: load **tracked**, re-raise, save, and clear the mark when every handler succeeds
- [ ] Add `[LoggerMessage]` warnings carrying identifiers and codes only — `PlaceOrderCommandHandler.LogMessages.cs`

## Edge cases

| Case | Behaviour |
|---|---|
| Same reference, same lines in a different order | Success, the first identifier. Line order does not matter to the comparison |
| Same reference, different quantities | `409 Orders.ReferenceAlreadyUsed`. No second order |
| Two identical attempts arriving together | The unique index refuses the loser's insert; it re-reads on a clean transaction and both answer `201` with the same identifier |
| A handler fails after the commit | `500 Orders.FollowUpIncomplete`, the order exists, `FollowUpPending` is true |
| The insert sits inside a savepoint | The dispatcher runs at the inner save, before the outer commit. A rollback then leaves handlers that acted on an order that never landed — assert the ordering, do not assume it |
| A retry while follow-up is still pending and still failing | `500` again. The order is left for the next attempt |
| A retry while follow-up is pending and now succeeding | `201` with the first identifier, and the mark is cleared |
| A product identifier naming nothing real | Recorded as given. No other module's data is read (AC-11) |

## Definition of Done

- [ ] An integration test places an order and asserts the row, its lines and the returned identifier
- [ ] A test issuing the same placement twice asserts one row and the same identifier both times
- [ ] A test with the same reference and different lines asserts `Orders.ReferenceAlreadyUsed` and one row
- [ ] A test registering a failing handler asserts the order exists, `FollowUpPending` is true, and the answer is `Orders.FollowUpIncomplete`
- [ ] A test retrying that placement with the handler now succeeding asserts success, the first identifier, and the mark cleared
- [ ] The happy path issues exactly two statements — T13's counter proves it
- [ ] No log line carries the caller reference or the line contents
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
