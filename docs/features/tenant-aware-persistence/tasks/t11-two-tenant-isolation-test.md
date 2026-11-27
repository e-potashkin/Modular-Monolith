---
id: T11
title: "Prove isolation with two tenants against databases the test creates"
layer: "tests"
deps: ["T10"]
blocks: []
acs: ["AC-10", "AC-01", "AC-06"]
files_hint: ["tests/", "src/SharedKernel/ModularMonolith.SharedKernel.TestUtilities/"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---

# T11 — Prove isolation with two tenants against databases the test creates

## Place in the sequence

- **Blocked by:** T10 — host composition · **Blocks:** — · **Wave:** 5 — needs the whole composition working.
- **Lane:** own lane — test projects do not overlap the others.

## Why (user story)

> **As a** service engineer
> **I want** isolation proven by a test that runs two tenants against real databases
> **So that** I can trust the claim instead of taking it on faith
>
> — `spec.md §4, US-03, verbatim` · full text: [spec.md](../spec.md)

Delivers the whole of that story: the claim becomes checkable rather than asserted.

## Inlined context

> Two tenants, each with its own database on a database engine the test starts and throws away.
> A shared or long-lived database does not satisfy this: the point is to exercise the separation
> itself.
>
> — `sad.md §6, flow F6, abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** the isolation test must run in ≤ 60 s for the two-tenant suite.
>
> — `spec.md §6, Isolation test runtime, verbatim` · full text: [spec.md](../spec.md)

> Integration tests run against real dependencies via containers, with database state reset
> between them.
>
> — `architecture-map.md §Conventions, Tests, abridged` · full text: [architecture-map.md](../../architecture-map.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

Creates two tenant databases and migrates both, plus the registry. Uses the same migrations the
service uses — no hand-built schema, or the test proves nothing about the real one.

— `data-model.md §Test fixtures, abridged` · full text: [data-model.md](../data-model.md)

## API contract

Exercises a tenant-scoped operation through the host, using the shared refusal and security schemes rather than bypassing them.

## Acceptance criteria

### AC-10 — happy path

> **Given** two tenants, each with its own database on a database engine the test starts and throws
> away, holding records of the same kind
> **When** the isolation test asks for one tenant's records
> **Then** the other tenant's records are absent from the answer, and the test fails if they are not.
> A shared or long-lived database does not satisfy this: the point is to exercise the separation
> itself, which only separate databases created for the test can show
>
> — `spec.md §5, AC-10, verbatim` · full text: [spec.md](../spec.md)

### AC-01 — happy path

> **Given** an authorized API caller whose credential names an enabled tenant
> **When** the caller asks for data their module holds
> **Then** the system answers with that tenant's data only
>
> — `spec.md §5, AC-01, verbatim` · full text: [spec.md](../spec.md)

### AC-06 — happy path

> **Given** a module author who has written a query with no mention of tenants
> **When** that query runs for a caller of one tenant
> **Then** it returns only that tenant's records, and the author wrote nothing to make that so
>
> — `spec.md §5, AC-06, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add a fixture starting one engine and creating two tenant databases — `…TestUtilities/`
- [ ] Migrate both, and the registry, with the service's own migration path
- [ ] Register both tenants, acting as each in turn through the real middleware
- [ ] Write a record as one tenant, read as the other, assert absence
- [ ] Assert the query the module wrote contains no mention of tenants

## Edge cases

| Case | Behaviour |
|---|---|
| The other tenant's record appears | The test fails — this is the assertion, not a guard |
| The engine is unavailable | The suite fails loudly rather than skipping silently |
| State left by a previous test | Reset between tests, so order cannot mask a leak |
| Both tenants share one database by misconfiguration | The registry refuses it, so the test cannot accidentally pass against one database |

## Definition of Done

- [ ] The suite creates two tenant databases, exercises both, and discards them
- [ ] The cross-tenant read assertion fails if isolation is broken — verified by temporarily breaking it
- [ ] The suite completes within 60 seconds
- [ ] It runs in continuous integration, not only locally
- [ ] lint + format clean
