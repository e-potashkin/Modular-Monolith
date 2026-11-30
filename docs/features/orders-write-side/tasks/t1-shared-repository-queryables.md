---
id: T1
title: "Expose tracked and untracked queryables from the shared repository"
layer: "infra"
deps: []
blocks: ["T8"]
acs: ["AC-04", "AC-08"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Application/Persistence", "src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence", "src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure/DependencyInjection.cs"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---
# T1 — Expose tracked and untracked queryables from the shared repository

## Place in the sequence

- **Blocked by:** nothing · **Blocks:** T8 — Place an order retry-safely · **Wave:** 1, it has no upstream and every handler needs it.
- **Lane:** own lane, but it is a **compile-coupled change**: `IRepository<T>` is an interface the shared `Repository<T>` implements, so the interface change and its implementer move in **one commit** — a standalone interface task could not build green. *Superseded in implementation:* no module-owned `OrderRepository` was built; the module registers the shared implementation directly.

## Why (user story)

> **As a** calling service
> **I want** a repeat of a placement I already sent to yield the same order and report success
> **So that** a timeout on my side costs me a duplicate order rather than nothing
>
> — `spec.md §4, US-02, verbatim` · full text: [spec.md](../spec.md)

This task provides the access path the retry comparison reads through: an **untracked** queryable and a **tracked** one. The retry behaviour itself lands in T8. *Superseded in implementation:* the check-before-execute read uses the **tracked** queryable, so one read serves both the comparison and a retry's re-raise — see `sad.md` §8 and `.claude/rules/performance.md`.

## Inlined context

> `IRepository<T>` gains `GetQueryable()` / `GetTrackingQueryable()` with a shared generic `Repository<T>` behind it (ADR-0006), so a handler composes its own query instead of the interface growing a named finder per use case.
>
> — `sad.md §5, building block view, abridged` · full text: [sad.md](../sad.md)

> A command that **mutates** an order loads it through `GetTrackingQueryable()` … tracked, because EF must see the change and because the domain-event dispatcher of ADR-0001 finds the aggregate in the `ChangeTracker`. … The one query reads through `GetQueryable()` — untracked — and projects straight into its DTO.
>
> *Superseded in implementation, 2026-11-30:* the check-before-execute read is **tracked**. One read serves both the comparison and the re-raise a retry owing follow-up work performs, which is what keeps the command inside the round-trip budget. See `sad.md` §8 and `.claude/rules/performance.md`.

>
> — `sad.md §5, "How a handler reaches data", abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** ADR-0006 returns `IQueryable` from the repository, so the aggregate boundary becomes a convention again — a handler *can* project a fragment of an order or query order lines around the root, and nothing stops it. `performance.md` and code review are the only guards today.
>
> — `sad.md §11, risk row, verbatim` · full text: [sad.md](../sad.md)

> **Hard rule:** EF Core reaches the Application layer through `IQueryable` and the `Microsoft.EntityFrameworkCore` using that `AnyAsync` / `FirstOrDefaultAsync` need. The architecture test enforces that the **Domain** layer references neither the mediator nor the ORM, and that stays true.
>
> — `sad.md §11, risk row, abridged` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-04 — US-02 — happy path, a retried placement is retry-safe

> **Given** a calling service that already placed an order with a given caller reference
> **When** it places an order again with that same caller reference, and the order it sends holds
> the same lines and quantities as the one already recorded
> **Then** the system records no second order, reports success, and returns the identifier of the
> order it recorded the first time — unless the first attempt left follow-up work unfinished, in
> which case AC-13b applies instead
>
> — `spec.md §5, AC-04, verbatim` · full text: [spec.md](../spec.md)

### AC-08 — US-04 — happy path, reading an order back

> **Given** a calling service and a recorded order
> **When** it fetches that order by its identifier
> **Then** the system returns the order's lines as product identifiers and quantities, its caller
> reference, its current lifecycle state, the moment the system placed it, and whether its
> follow-up work is still unfinished, and changes nothing
>
> — `spec.md §5, AC-08, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add `GetQueryable()` and `GetTrackingQueryable()` to `IRepository<T>` — `src/SharedKernel/ModularMonolith.SharedKernel.Application/Persistence/Persistence.cs`
- [ ] Add the shared generic implementation `Repository<T>` — `src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/Repository.cs`
- [ ] Register the shared `Repository<Order>` directly — `src/Modules/Orders/…Infrastructure/DependencyInjection.cs`. *Superseded in implementation:* this task first called for an `OrderRepository` deriving from the shared type and a marker interface. Neither was built — a subclass that adds no method is a type with nothing to say (`.claude/rules/csharp.md`), and ADR-0006 records the change.
- [ ] Confirm the architecture test for the Domain layer still passes — `tests/ModularMonolith.ArchitectureTests/LayeringTests.cs`

## Edge cases

| Case | Behaviour |
|---|---|
| A handler calls `GetQueryable()` and then mutates the result | EF does not see the change, so nothing is saved. The untracked path is for projection, and for a comparison with no follow-on write |
| A handler projects a fragment of an order around the root | Compiles and runs. Nothing stops it today — the §11 risk above records this, and an architecture test closing it is roadmap step 6 |

## Definition of Done

- [ ] `IRepository<T>` exposes both queryables and the shared `Repository<T>` implements them
- [ ] The module registers the shared `Repository<Order>` directly and the solution builds with `TreatWarningsAsErrors` on
- [ ] A unit test asserts `GetQueryable()` returns an untracked query and `GetTrackingQueryable()` a tracked one
- [ ] The Domain-layer architecture test still passes — the ORM has not reached Domain
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
