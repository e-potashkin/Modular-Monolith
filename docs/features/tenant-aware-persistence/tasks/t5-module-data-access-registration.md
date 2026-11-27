---
id: T5
title: "Give a module tenant-aware data access from one registration call"
layer: "infra"
deps: ["T3", "T4"]
blocks: ["T10"]
acs: ["AC-06"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/", "src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/DependencyInjection.cs"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---

# T5 — Give a module tenant-aware data access from one registration call

## Place in the sequence

- **Blocked by:** T3 — connection holder, T4 — scope primitive · **Blocks:** T10 — host composition · **Wave:** 3 — needs the connection holder and the scope primitive.
- **Lane:** shares `…Infrastructure/Persistence/` with T3 — serialized.

## Why (user story)

> **As a** module author
> **I want** to read and write my module's data without writing anything about tenants
> **So that** I cannot reach another tenant's data by forgetting something
>
> — `spec.md §4, US-01, verbatim` · full text: [spec.md](../spec.md)

Delivers the whole of that story: the one call a module writes, after which it writes nothing about tenants anywhere.

## Inlined context

> One call, applied whole, matching the existing migration-target registration so a module
> declares its persistence in two symmetrical lines.
>
> — `adr/0009 §Decision outcome, abridged` · full text: [ADR-0009](./adr/0009-one-registration-call-per-module-context.md)

> **Hard rule:** the wiring must be all-or-nothing. A partially applied tenancy configuration is
> the failure this increment exists to prevent.
>
> — `adr/0009 §Decision drivers, verbatim` · full text: [ADR-0009](./adr/0009-one-registration-call-per-module-context.md)

> Module persistence is registered **scoped** because connection options vary per tenant, and a
> cached singleton would serve one tenant's data to another.
>
> — `architecture-map.md §Conventions, verbatim` · full text: [architecture-map.md](../../architecture-map.md)

> **Hard rule:** a module never maps another module's table, and there are no cross-schema foreign
> keys.
>
> — `adr/0004 §Decision outcome, abridged` · full text: [ADR-0004](../../adr/0004-module-owned-migrations.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No new schema. The call wires an existing module context to the current tenant's database and to
the module's own schema, and puts that context's migrations-history table in that same schema under
the tool's default name.

— `data-model.md §Conventions, abridged` · full text: [data-model.md](../data-model.md)

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-06 — happy path

> **Given** a module author who has written a query with no mention of tenants
> **When** that query runs for a caller of one tenant
> **Then** it returns only that tenant's records, and the author wrote nothing to make that so
>
> — `spec.md §5, AC-06, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add one registration method taking the module's context type and its schema — `…Infrastructure/DependencyInjection.cs`
- [ ] Behind it: resolve the tenant's data source, point the context at the module's schema, set the history table, register scoped
- [ ] Make it refuse at startup if a module registers the same schema twice
- [ ] Mirror the shape of the existing migration-target registration so a module has two symmetrical lines
- [ ] Add an architecture test asserting no module project references the tenancy types directly

## Edge cases

| Case | Behaviour |
|---|---|
| Two modules register the same schema | Startup fails, naming both — schemas are owned, not shared |
| A context is resolved with no tenant in scope | Refused by the scope primitive, with the named reason |
| A module resolves a context outside a request | Works, provided it is inside a child scope opened by the runner |
| A context that should not be tenant-scoped | Simply does not use this call — visible by its absence, not by an opt-out |

## Definition of Done

- [ ] A test registers a module context with this call and asserts a query returns only the current tenant's rows
- [ ] A test asserts two modules claiming one schema fail at startup
- [ ] An architecture test asserts no module reads the tenant context from a handler or repository
- [ ] The module under test contains no line mentioning tenants
- [ ] lint + format clean
