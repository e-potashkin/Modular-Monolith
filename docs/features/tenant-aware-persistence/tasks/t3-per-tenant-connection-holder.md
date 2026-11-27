---
id: T3
title: "Hold one connection pool per tenant, sized by the service"
layer: "infra"
deps: ["T1"]
blocks: ["T5"]
acs: ["AC-12"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/"]
owner: "Eugene Potashkin"
estimate: "L"
context_budget: "M"
status: "todo"
step: ""
---

# T3 — Hold one connection pool per tenant, sized by the service

## Place in the sequence

- **Blocked by:** T1 — credential-free location column · **Blocks:** T5 — module data access registration · **Wave:** 2 — needs the location column from T1 as its key.
- **Lane:** shares `…Infrastructure/Persistence/` with T5 — serialized.

## Why (user story)

> **As an** operator
> **I want** the service's resource use to stay bounded as tenants are added
> **So that** growth does not end in an outage that only a restart clears
>
> — `spec.md §4, US-06, verbatim` · full text: [spec.md](../spec.md)

Delivers the part of that story that keeps what the service holds for tenants bounded by figures the service itself sets.

## Inlined context

> The service now holds one connection pool per tenant, builds it itself so the pool size is its
> own rather than whatever registered the tenant, shares it across that tenant's modules, and
> creates data access objects per unit of work.
>
> — `adr/0007 §Decision outcome, abridged` · full text: [ADR-0007](../../../adr/0007-per-tenant-data-source-not-context-pooling.md)

> **Hard rule:** release happens on disable or relocation only, never on idleness or a count, and
> only after work in flight has finished. An earlier system evicted idle pools on a timer and
> removed the behaviour: disposal raced scopes that still held the pool, and requests failed when
> opening a connection.
>
> — `adr/0007 §Decision outcome, abridged` · full text: [ADR-0007](../../../adr/0007-per-tenant-data-source-not-context-pooling.md)

> Connections held per tenant, per process — ≤ 4, and the figure is the service's, not the
> registry's: the service overwrites whatever pool settings a tenant's registered location carries
> before using it.
>
> — `spec.md §6, Connections held per tenant, verbatim` · full text: [spec.md](../spec.md)

> **Do not pool the data access objects themselves.** Pooling recycles objects that can carry
> state across a tenant boundary, and it owns no connections — the driver does.
>
> — `adr/0007 §Context, abridged` · full text: [ADR-0007](../../../adr/0007-per-tenant-data-source-not-context-pooling.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Column | Type | Constraints | Change |
|---|---|---|---|
| `Location` | `varchar(512)` | NOT NULL, UNIQUE | read-only — the cache key |
| `ConnectionString` | `varchar(1024)` | NOT NULL | read-only — used to build the pool, never used as a key |

— `data-model.md §Entities, admin.tenants, abridged` · full text: [data-model.md](../data-model.md)

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-12 — error

> **Given** a service serving many tenants over a long period
> **When** a tenant's held entry expires and the service re-reads the registry, finding the tenant no
> longer enabled or placed at a different location
> **Then** the connections that copy of the service was holding for that tenant are released once
> work already in flight for it has finished, and that copy then holds none for it. Expiry triggers
> the re-read whether or not anything is asking for that tenant, so a tenant that has gone quiet is
> still noticed; the deadline is therefore the staleness window plus one registry read. Releasing is
> never triggered by a tenant merely being idle or by a count being exceeded: an idle tenant's
> connections are already returned without releasing anything, and releasing underneath work in
> flight is how a service breaks requests it had already accepted. Each copy detects and releases on
> its own schedule, so the criterion is about one copy, not the fleet
>
> — `spec.md §5, AC-12, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Build one driver-level data source per tenant, keyed by `Location` not by the connection string — `…Infrastructure/Persistence/`
- [ ] Overwrite the pool settings when building it: maximum 4, minimum 0, idle lifetime, timeout — a registered location asking for 50 still yields 4
- [ ] Share that one data source across every module context of the tenant
- [ ] Release on disable or relocation only, after in-flight work ends — never on a timer, never on a count
- [ ] Detection is entry expiry re-reading the registry, so a tenant with no traffic is still noticed; the deadline is the staleness window plus one read
- [ ] Delete the per-tenant context-factory cache and its tenant limit if any remains

## Edge cases

| Case | Behaviour |
|---|---|
| A registered location asks for 50 connections | The service still holds at most 4 — its figure wins |
| 8 concurrent operations for one tenant | Work waits, then fails after 15 seconds, rather than opening a fifth connection |
| A tenant goes idle | Its connections return on their own within 70 seconds; the tenant is NOT evicted |
| A tenant is disabled while a request is in flight | Release waits for that request to finish |
| A disabled tenant has no traffic at all | Its entry still expires, the re-read still happens, and release still occurs — the criterion must not depend on someone asking for that tenant |
| Another copy of the service holds the same tenant | Each copy detects and releases on its own schedule; the criterion is about one copy, not the fleet |
| A thousand unknown identifiers are named | No data source is built for any of them |

## Definition of Done

- [ ] A test registers a tenant asking for 50 connections and asserts the server shows at most 4
- [ ] A test drives 8 concurrent operations for one tenant and observes waiting, not growth
- [ ] A test stops traffic and asserts 0 connections within 70 seconds without eviction
- [ ] A test disables a tenant mid-request and asserts the in-flight request completes
- [ ] A test disables a tenant with no traffic and asserts release still happens within the window plus one read
- [ ] No pooled data access object exists anywhere in the solution
- [ ] lint + format clean
