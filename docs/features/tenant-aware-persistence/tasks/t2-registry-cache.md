---
id: T2
title: "Cache the tenant registry with an absolute expiry"
layer: "infra"
deps: []
blocks: ["T6", "T9"]
acs: ["AC-05"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Tenancy/"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "todo"
step: ""
---

# T2 — Cache the tenant registry with an absolute expiry

## Place in the sequence

- **Blocked by:** — · **Blocks:** T6 — tenant resolution middleware, T9 — per-tenant runner · **Wave:** 1 — independent of the schema change; the middleware and the runner both read through it.
- **Lane:** shares `…Infrastructure/Tenancy/` with T1 and T3 — serialized.

## Why (user story)

> **As an** API caller
> **I want** my request answered from my own tenant's data
> **So that** what I see is mine and nobody else's
>
> — `spec.md §4, US-02, verbatim` · full text: [spec.md](../spec.md)

Delivers the part of that story that stops the registry being read on every request, without letting a disabled tenant be served indefinitely.

## Inlined context

> The entry expires 60 s after it was written, not 60 s after it was last used — a continuously
> busy tenant must expire on the same schedule as an idle one, or a disabled tenant with traffic
> would never be refused.
>
> — `spec.md §6, Registry staleness window, verbatim` · full text: [spec.md](../spec.md)

> Registry reads per request — ≤ 1, and 0 while the tenant is held in the cache.
>
> — `spec.md §6, Registry reads per request, verbatim` · full text: [spec.md](../spec.md)

> **Hard rule:** no ceiling imposed by the service on tenants held — the number is whatever the
> registry enables. Exactly 0 is held for any identifier that is not an enabled tenant, however
> many are named.
>
> — `spec.md §6, Tenants held at once, verbatim` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes. This task reads the registry; T1 changes it.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-05 — cross-context

> **Given** a tenant that the registry does not list as enabled
> **When** a request names that tenant, more than the registry's stated staleness window after it
> was disabled
> **Then** no module's data is reachable for it, whatever the caller's credential says. Within that
> window the tenant may still be served, which is the accepted cost of not reading the registry on
> every request; the window is stated in §6 and is the same figure operators are told to wait for
> after disabling a tenant
>
> — `spec.md §5, AC-05, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add an absolute-expiry cache in front of the registry reader — `…Infrastructure/Tenancy/TenantRegistry.cs`
- [ ] Expiry runs from when the entry was written; reading it must not extend it
- [ ] An identifier that resolves to no enabled tenant caches nothing at all
- [ ] Expose the window as configuration, defaulting to 60 seconds
- [ ] Count registry reads so the per-request figure can be asserted
- [ ] An expiring entry triggers a re-read even when nothing is asking for that tenant, so the connection holder learns a tenant was disabled — this is what makes release reach a quiet tenant

## Edge cases

| Case | Behaviour |
|---|---|
| A tenant under constant traffic is disabled | Still served until its entry expires, never longer — expiry is absolute, not sliding |
| A thousand unknown identifiers are named | Nothing is retained for any of them, and no connection is opened |
| The registry is unreachable | Tenants currently held keep being served; those whose entries expired are refused |
| Two requests for the same uncached tenant arrive together | At most one registry read, or two that both succeed — never a cached miss stored as a hit |
| An entry expires while no request is in flight | The re-read still happens, because release depends on it |

## Definition of Done

- [ ] A test disables a tenant under sustained traffic and asserts refusal within the window
- [ ] A test asserts zero registry reads on a repeated request for a held tenant
- [ ] A test names 1000 unknown identifiers and asserts nothing is retained
- [ ] every Hard Rule inlined above still holds
- [ ] lint + format clean
