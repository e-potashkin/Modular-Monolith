---
id: T10
title: "Compose the host so the tenancy pieces run in the right order"
layer: "wiring"
deps: ["T5", "T6", "T9"]
blocks: ["T11", "T12", "T13", "T14"]
acs: ["AC-01"]
files_hint: ["src/Host/ModularMonolith.Host/Program.cs", "src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/DependencyInjection.cs"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "todo"
step: ""
---

# T10 — Compose the host so the tenancy pieces run in the right order

## Place in the sequence

- **Blocked by:** T5 — module data access, T6 — resolution middleware, T9 — per-tenant runner · **Blocks:** T11, T12, T13 — the test tasks, T14 — conventions · **Wave:** 4 — everything it registers must exist first.
- **Lane:** shares `Program.cs` with T6 and T7 — serialized.

## Why (user story)

> **As an** API caller
> **I want** my request answered from my own tenant's data
> **So that** what I see is mine and nobody else's
>
> — `spec.md §4, US-02, verbatim` · full text: [spec.md](../spec.md)

Delivers the arrangement that makes the story true end to end rather than piece by piece.

## Inlined context

> Middleware ordering becomes load-bearing: it must run after whatever validates the credential
> and before anything that reads data.
>
> — `adr/0008 §Consequences, verbatim` · full text: [ADR-0008](./adr/0008-establish-the-tenant-in-middleware.md)

> **Hard rule:** scope validation runs in development only. In production a singleton that
> captures a scoped tenant context is not caught at startup and silently serves the first tenant
> forever.
>
> — `sad.md §11, R3 context, abridged` · full text: [sad.md](../sad.md)

> The service refuses to start rather than exceed the connection headroom silently: tenants held
> × connections per tenant ≤ 80% of the server's limit.
>
> — `spec.md §6, Headroom, abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

The probes keep `security: []` and stay exempt from tenant establishment. No new operation.

— `contracts/openapi.yaml, paths./health and ./health/ready, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-01 — happy path

> **Given** an authorized API caller whose credential names an enabled tenant
> **When** the caller asks for data their module holds
> **Then** the system answers with that tenant's data only
>
> — `spec.md §5, AC-01, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Register the tenancy services and the runner — `…Infrastructure/DependencyInjection.cs`
- [ ] Place the resolution middleware after credential validation, before routing — `Program.cs`
- [ ] Keep the probe exemptions beside the middleware registration, not scattered
- [ ] Turn on scope validation in every environment, not development only
- [ ] Add the startup check comparing configured connections and tenants against the server's limit

## Edge cases

| Case | Behaviour |
|---|---|
| A singleton captures the scoped tenant context | Startup fails, in every environment |
| The configured figures exceed the server's headroom | Startup fails, naming both figures |
| The migrate start mode runs | Takes the same composition; no request pipeline is built |
| A module is registered twice | Startup fails, naming it |

## Definition of Done

- [ ] The host starts, the probes answer, and a tenant-scoped request reaches a module
- [ ] A test asserts a captured scoped service fails startup
- [ ] A test asserts the headroom check fails startup when the figures exceed the limit
- [ ] The migrate start mode still completes across every tenant
- [ ] lint + format clean
