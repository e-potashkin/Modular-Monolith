---
id: T6
title: "Establish the tenant before routing, or refuse identically"
layer: "ports"
deps: ["T2", "T4"]
blocks: ["T7", "T8", "T10"]
acs: ["AC-01", "AC-02", "AC-02b", "AC-03", "AC-04", "AC-05"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Api/Tenancy/", "src/Host/ModularMonolith.Host/Program.cs"]
owner: "Eugene Potashkin"
estimate: "L"
context_budget: "M"
status: "todo"
step: ""
---

# T6 — Establish the tenant before routing, or refuse identically

## Place in the sequence

- **Blocked by:** T2 — registry cache, T4 — scope primitive · **Blocks:** T7 — startup warning, T8 — operator record, T10 — host composition · **Wave:** 2 — needs the registry cache and the scope primitive.
- **Lane:** shares `Program.cs` with T7 and T10 — serialized.

## Why (user story)

> **As an** API caller
> **I want** my request answered from my own tenant's data
> **So that** what I see is mine and nobody else's
>
> — `spec.md §4, US-02, verbatim` · full text: [spec.md](../spec.md)

Delivers the core of that story: the tenant is established once, from a source the caller cannot forge, before any module runs.

## Inlined context

> One piece of middleware runs for every request; endpoints that are not tenant-scoped — the
> liveness and readiness probes — are named as exemptions. A module is not involved and therefore
> cannot forget.
>
> — `sad.md §4, decision 1, verbatim` · full text: [sad.md](../sad.md)

> **Hard rule:** the list is of exemptions rather than inclusions on purpose: forgetting to exempt
> a new probe breaks that probe loudly in development, whereas forgetting to include a new
> endpoint would leak silently in production. The asymmetry is the point.
>
> — `adr/0008 §Decision outcome, verbatim` · full text: [ADR-0008](./adr/0008-establish-the-tenant-in-middleware.md)

> Middleware ordering becomes load-bearing: it must run after whatever validates the credential
> and before anything that reads data.
>
> — `adr/0008 §Consequences, verbatim` · full text: [ADR-0008](./adr/0008-establish-the-tenant-in-middleware.md)

> Unknown and disabled take the same route through the registry, so their refusals cannot be told
> apart by timing. No tenant supplied is refused before the registry is consulted and may be
> faster — that reveals only what the caller already knows.
>
> — `sad.md §6, flow F2 notes, verbatim` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes. This task reads the registry through the cache built in T2.

## API contract

- Every tenant-scoped operation gains the shared refusal: `TenantNotEstablished` → `403` with
  `{code: tenant.not_established, message}` and **no `details`**.
- `tenant.not_established` is the single code for all three cases. Splitting it into three would
  let a caller discover which tenant identifiers exist.
- The probes declare `security: []` and are exempt.

— `contracts/openapi.yaml, components.responses.TenantNotEstablished, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-01 — happy path

> **Given** an authorized API caller whose credential names an enabled tenant
> **When** the caller asks for data their module holds
> **Then** the system answers with that tenant's data only
>
> — `spec.md §5, AC-01, verbatim` · full text: [spec.md](../spec.md)

### AC-02 — error

> **Given** an API caller whose credential names no tenant, names a tenant the registry does not
> hold, or names a tenant that is not enabled
> **When** the caller makes any tenant-scoped request
> **Then** the system refuses the request, and its answer is the same in all three cases, revealing
> nothing about which tenant identifiers exist
>
> — `spec.md §5, AC-02, verbatim` · full text: [spec.md](../spec.md)

### AC-02b — error, timing

> **Given** one thousand refused requests naming unknown tenants and one thousand naming disabled
> tenants, measured under the same conditions
> **When** an observer compares the two median refusal times
> **Then** they differ by no more than one millisecond, which is below the noise of a network round
> trip and so carries no usable signal about which tenant identifiers exist. A request naming no
> tenant at all is refused before the registry is consulted and may be measurably faster: that
> reveals only that the caller supplied nothing, which the caller already knows, and equalising it
> would mean paying a lookup on every anonymous request
>
> — `spec.md §5, AC-02b, verbatim` · full text: [spec.md](../spec.md)

### AC-03 — authorization

> **Given** any deployment, whether or not it accepts a tenant from the request
> **When** the caller's signed credential names a tenant and the request also carries one
> **Then** the system serves the tenant the credential names and ignores the one the request carries,
> so enabling the request as a source can never move an authenticated caller to another tenant
>
> — `spec.md §5, AC-03, verbatim` · full text: [spec.md](../spec.md)

### AC-04 — authorization

> **Given** a deployment that has deliberately enabled accepting the tenant from the request
> **When** a caller whose credential names no tenant supplies one in the single request header whose
> name configuration fixes — a header and nothing else, so the surface is one field rather than a
> family of places
> **Then** the system serves that tenant, and this is the only circumstance in which a tenant
> supplied by the caller is used
>
> — `spec.md §5, AC-04, verbatim` · full text: [spec.md](../spec.md)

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

- [ ] Add the middleware: read the tenant from the credential, then — only if enabled — from the one configured request header, which is the sole admissible fallback source — `…Api/Tenancy/`
- [ ] Look the tenant up through the cache; refuse missing, unknown and disabled with one code and no details
- [ ] Hold the exemption list for the probes, and refuse anything not on it that has no tenant
- [ ] Set the tenant on the scope exactly once, through the primitive from T4
- [ ] Register it after credential validation and before routing — `src/Host/ModularMonolith.Host/Program.cs`

## Edge cases

| Case | Behaviour |
|---|---|
| Credential names a tenant and the request also carries one | The credential wins; the request's value is ignored |
| Credential names none, request source disabled | Refused |
| Credential names none, request source enabled | The configured field is used |
| Unknown tenant | Refused, indistinguishably from disabled, by response and by timing |
| Disabled tenant, still within the staleness window | Served — the accepted cost of not reading the registry per request |
| A new endpoint nobody exempted | Refused — the safe direction of the asymmetry |
| The request carries the tenant header twice | Treated as absent rather than picking one, so the choice is never silent |
| A tenant is supplied by query, route or host instead | Ignored — a header is the only admissible source, so the surface stays one field |

## Definition of Done

- [ ] A test asserts the credential wins when both sources name a tenant
- [ ] A test asserts missing, unknown and disabled produce byte-identical responses
- [ ] A test asserts the probes are reachable with no credential at all
- [ ] A test asserts a tenant-scoped request with no tenant never reaches a handler
- [ ] every Hard Rule inlined above still holds
- [ ] lint + format clean
