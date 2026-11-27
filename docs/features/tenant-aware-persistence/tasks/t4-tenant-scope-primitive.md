---
id: T4
title: "Make a scope carry one tenant for its whole life, and refuse work without one"
layer: "app"
deps: []
blocks: ["T5", "T6", "T9"]
acs: ["AC-07", "AC-08"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Application/Tenancy/", "src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Tenancy/TenantContext.cs"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---

# T4 — Make a scope carry one tenant for its whole life, and refuse work without one

## Place in the sequence

- **Blocked by:** — · **Blocks:** T5 — module data access, T6 — resolution middleware, T9 — per-tenant runner · **Wave:** 1 — nothing precedes it; three tasks depend on it.
- **Lane:** shares the tenancy files with T2 — serialized.

## Why (user story)

> **As a** module author
> **I want** to state which tenant a background task acts for
> **So that** work outside a request cannot act on the wrong tenant or on none
>
> — `spec.md §4, US-05, verbatim` · full text: [spec.md](../spec.md)

Delivers the guarantee the other tasks rely on: a unit of work has one tenant, fixed, or it refuses to run.

## Inlined context

> A scope keeps its tenant for its whole life and cannot be moved to another. Scopes may nest:
> work inside one tenant's scope may open a child scope for a different tenant, which is how work
> for several tenants is carried out.
>
> — `CONTEXT.md §Domain terms, tenant scope, verbatim` · full text: [CONTEXT.md](../CONTEXT.md)

> **Hard rule:** nothing uses ambient state for this. Ambient tenant identity is documented as
> brittle in exactly this setting — one scheduler preserves such state across job runs on a
> worker, and in another it failed to reach the job body at all.
>
> — `adr/0010 §Decision drivers, abridged` · full text: [ADR-0010](./adr/0010-per-tenant-runner-for-background-work.md)

> The current implementation's setter has no guard: a second call changes the current tenant while
> a context already resolved in that scope stays bound to the first. That is the silent
> cross-tenant write this task closes.
>
> — `sad.md §8, tenant scope, abridged` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-07 — domain invariant

> **Given** work that reads or writes a tenant's data
> **When** it runs with no tenant established
> **Then** the system refuses to carry it out and says that no tenant was established, rather than
> choosing one
>
> — `spec.md §5, AC-07, verbatim` · full text: [spec.md](../spec.md)

### AC-08 — domain invariant

> **Given** a tenant scope that is already serving one tenant
> **When** anything attempts to change which tenant that same scope serves
> **Then** the system refuses, so one scope serves one tenant for its whole life. A new child scope
> may serve a different tenant, which is how work for several tenants is carried out; the rule binds
> one scope, not the chain of scopes it sits in
>
> — `spec.md §5, AC-08, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Make the setter refuse a second, different tenant on the same scope — `…Infrastructure/Tenancy/TenantContext.cs`
- [ ] Setting the same tenant again is a no-op, not a failure
- [ ] Keep `Require()` throwing with a message naming the missing tenant, not a connection error
- [ ] Add the child-scope helper that opens a new scope and sets its tenant once — `…Application/Tenancy/`
- [ ] Add an architecture test asserting no module reads the tenant context from a handler or repository

## Edge cases

| Case | Behaviour |
|---|---|
| The same tenant is set twice on one scope | Accepted, no change |
| A different tenant is set on a scope that already has one | Refused — the scope is not reassignable |
| Work reaches data access with no tenant established | Refused, saying no tenant was established — not a connection error |
| A child scope takes a different tenant from its parent | Allowed — this is how work across tenants is done |

## Definition of Done

- [ ] A test asserts a second, different tenant on one scope is refused
- [ ] A test asserts data access with no tenant refuses with the named reason
- [ ] A test asserts a child scope may hold a different tenant
- [ ] Nothing in the solution stores tenant identity in ambient state
- [ ] lint + format clean
