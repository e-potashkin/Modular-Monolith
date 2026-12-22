---
id: T21
title: "Dispatch domain events after the commit even when the caller has gone"
layer: "infra"
deps: []
blocks: ["T29"]
acs: ["AC-13", "AC-13b", "AC-15"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs", "tests/ModularMonolith.SharedKernel.Tests/Persistence/DomainEventDispatchInterceptorTests.cs", "src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/PublishProductDiscontinuedHandler.cs"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T21 — Dispatch domain events after the commit even when the caller has gone

Follow-up to the review of 2026-12-22: [review-2026-12-22.md](../_review/review-2026-12-22.md).

## Findings to resolve

### F1 — [stage-2] A caller that disconnects after the commit loses the module event

- **Where:** `src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs:56`
- **Touches:** AC-13, AC-13b
- **Severity:** should-fix. Confirmed at runtime.
- **Problem:** The interceptor passes the request's `CancellationToken` to handlers that run after the commit. A cancelled token makes the publish fail. The product is discontinued, its open orders stay open, and a repeated call answers 409. The owner accepted a lost event for a failed reaction and a stopped process, not for this case.
- **Fix:** Dispatch with `CancellationToken.None`. Test a token cancelled between the save and the dispatch.
- **Verdict:** Fix now.

### F14 — [stage-1] The worked domain-event handler bypasses the kernel abstraction

- **Where:** `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Application/Commands/DiscontinueProduct/PublishProductDiscontinuedHandler.cs:13`
- **Touches:** AC-15; `sad.md:68`
- **Severity:** minor. Confirmed.
- **Problem:** It implements MediatR's `INotificationHandler` directly. The kernel offers `IDomainEventHandler<T>` for this.
- **Fix:** Implement `IDomainEventHandler<ProductDiscontinued>`.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

### AC-13 (US-07) — cross-context, open orders follow a discontinued product

> **Given** four orders — two open orders carrying a product, a confirmed order carrying the same
> product, and an open order that does not carry it
> **When** the calling service discontinues that product
> **Then** within the time §6 sets, both of the first two orders are cancelled and each records the
> move, the other two are unchanged, and the Catalog did this without knowing that Orders exists: a
> domain-event handler in the Catalog turned the recorded fact into a module event and handed it to
> the event bus. An order placed while the product was being discontinued can miss the reaction and
> stay open, and an open order can be confirmed before the reaction reaches it; the owner accepted
> both (§1)
>
> — `spec.md §5, AC-13, verbatim`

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

- [x] A test cancels the token between the save and the dispatch and the handler still runs with a token that is not cancelled; the Catalog's handler implements IDomainEventHandler.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
