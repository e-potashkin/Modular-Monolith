---
id: T9
title: "Run background work for every tenant under the migration failure policy"
layer: "app"
deps: ["T2", "T4"]
blocks: ["T10"]
acs: ["AC-09"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Application/Tenancy/", "src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Tenancy/"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---

# T9 — Run background work for every tenant under the migration failure policy

## Place in the sequence

- **Blocked by:** T2 — registry cache, T4 — scope primitive · **Blocks:** T10 — host composition · **Wave:** 2 — needs the registry cache and the scope primitive.
- **Lane:** shares the tenancy files with T2 and T4 — serialized.

## Why (user story)

> **As a** module author
> **I want** to state which tenant a background task acts for
> **So that** work outside a request cannot act on the wrong tenant or on none
>
> — `spec.md §4, US-05, verbatim` · full text: [spec.md](../spec.md)

Delivers the mechanism that story names: the means the skeleton provides for stating which tenant background work acts for.

## Inlined context

> The runner opens a fresh child scope per tenant, sets the tenant once in that scope, processes
> tenants sequentially, and applies the established failure policy.
>
> — `adr/0010 §Decision outcome, verbatim` · full text: [ADR-0010](./adr/0010-per-tenant-runner-for-background-work.md)

> **Hard rule:** a failure with no prior success stops the pass as systemic; a failure after at
> least one success is recorded and the pass continues, exiting non-zero either way.
>
> — `adr/0006 §Decision outcome, abridged` · full text: [ADR-0006](../../adr/0006-migration-failure-policy.md)

> 'In a fixed order' is load-bearing — the systemic rule keys on the first tenant, so an unstable
> order would make which tenant carries that risk unpredictable.
>
> — `sad.md §6, flow F3, abridged` · full text: [sad.md](../sad.md)

> The runner must also be what a message consumer uses, with the tenant taken from the message
> rather than from the registry — otherwise consumers grow their own way and the single place
> becomes two. That hook is specified, not built here.
>
> — `adr/0010 §Consequences, abridged` · full text: [ADR-0010](./adr/0010-per-tenant-runner-for-background-work.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes. The runner reads the enabled tenants through the registry cache.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-09 — happy path

> **Given** a module author with background work to run for several tenants
> **When** they run it through the skeleton's per-tenant runner — either the entry point that takes
> the tenants they name, or the one that covers every enabled tenant, each named so the call site
> says which it is — and the runner opens one child scope per tenant and processes tenants one at a
> time
> **Then** each tenant's work is carried out against that tenant's data; a failure before any tenant
> has succeeded stops the run as systemic, a failure after at least one success is recorded and the
> run continues, and the run reports which tenants succeeded and which failed — the same policy the
> migration pass already follows, so there is one failure rule to learn rather than two
>
> — `spec.md §5, AC-09, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add TWO named entry points: one taking the tenants the caller names, one covering every enabled tenant — `…Application/Tenancy/`
- [ ] Name them so the call site says which it is; the estate-wide one must be the deliberate choice, not the default
- [ ] Apply the failure policy: stop if the first tenant fails, record and continue after any success
- [ ] Return which tenants succeeded and which failed, so a caller can exit non-zero
- [ ] Reuse the failure-policy type the migration runner already has rather than writing a second one
- [ ] The caller-supplied entry point is what the consumer hook will use later, with the tenant taken from the message

## Edge cases

| Case | Behaviour |
|---|---|
| The first tenant fails | The run stops, treated as systemic; nothing else is attempted |
| A later tenant fails | Recorded against that tenant; the run continues |
| No enabled tenants | The run reports nothing to do rather than failing |
| The caller names a tenant that is not enabled | Refused for that tenant, named in the report — the runner does not silently skip it |
| The estate-wide entry point is used | A pool is opened for every enabled tenant, which interacts with the capacity rule — the task must say so where a caller will read it |
| Work is cancelled mid-run | Stops between tenants, never mid-tenant without reporting it |
| A tenant is disabled during the run | Its work still completes — the list was taken at the start |

## Definition of Done

- [ ] A test asserts a first-tenant failure stops the run and attempts no other tenant
- [ ] A test asserts a later failure is recorded and the remaining tenants still run
- [ ] A test asserts each tenant's work ran against that tenant's data
- [ ] A test covers both entry points, including a caller naming one tenant
- [ ] The failure policy is the same code the migration pass uses, not a copy
- [ ] lint + format clean
