---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead", "Security Lead"]
updated_at: "2026-11-27"
feature_size: "L"
---

# Spec — tenant-aware-persistence

> **Glossary:** [CONTEXT](./CONTEXT.md)
> **Inputs used:** [`docs/idea-brief.md`](../../idea-brief.md) §2, §5, §7 · [`docs/roadmap.md`](../../roadmap.md) step 2 · [`docs/architecture-map.md`](../../architecture-map.md) · ADR-0003, ADR-0004, ADR-0006 · the SharedKernel tenancy and persistence code materialized by the scaffold stage.

## 1. Context

A service built from this skeleton serves several tenants, and each tenant's data lives in its own
database. Today the skeleton can enumerate tenants and migrate their databases, but it cannot yet
serve a request on behalf of one: nothing decides which tenant an incoming call is for, and no
module can obtain a connection to that tenant's database. A module author therefore has nowhere to
put a query, and a service engineer has no example of how isolation is actually achieved. That is
what this increment adds.

The reason it matters more than its size suggests is the failure mode. When tenant isolation
breaks, it does not raise an error. One tenant reads another tenant's data, the request succeeds,
and the only evidence is in the data the caller received. Every decision below is shaped by making
that failure impossible to reach quietly: the identifier cannot be chosen by the caller, work
outside a tenant scope fails loudly rather than guessing, and the isolation itself is asserted by a
test that runs two tenants side by side rather than being argued for in a document.

**What this increment covers.** The roadmap sizes step 2 as XL. The scaffold stage already built
and tested the tenant registry, the tenant context, a per-tenant context factory, the migration
targets, the migration runner and its failure policy. What remains — establishing the tenant on a
request, the data access modules consume, scoping background work, and proving isolation — is
sized L. This spec covers that remainder and nothing else.

**The committed approach.** Isolation is enforced by which database a request connects to, not by
how its queries are written. The tenant is established once, at the edge, from a credential the
caller cannot forge; everything downstream reads it rather than deciding it. Work that has no
tenant established refuses to run rather than falling back to a default. Module authors receive
this as ordinary data access — they ask for their module's store and get the current tenant's — so
the safe path is also the path of least effort.

<!-- Decision overrides land here. -->

## 2. Goals

- A module author can read and write their module's **relational** data without writing any tenancy
  code, and without being able to reach another tenant's rows by mistake.
- A service engineer can see tenant isolation demonstrated by a test that exercises two tenants
  against real databases, rather than inferring it from documentation.
- An operator can tell, from the service's own signals, when a request was refused because its
  tenant could not be established.
- Tenant resolution adds a bounded, measurable cost to a request, so that serving many tenants
  does not degrade a service built from the skeleton.

## 3. Non-goals

- **Provisioning tenants.** Creating a tenant, creating its database and registering it is the job
  of whatever owns customer onboarding; this increment reads the registry and does not write to it
  beyond the development-time seeding that already exists.
- **Authentication.** The skeleton validates nothing about the caller's credential beyond reading
  the tenant from it; issuing and verifying tokens belongs to the service that adopts the skeleton.
- **Authorization within a tenant.** Deciding what a caller may do once their tenant is known is a
  separate concern, deliberately left to a later increment.
- **Moving a tenant between databases or servers.** Relocation, and the routing it implies, is out
  of scope; the registry holds one location per tenant.
- **Tenant scoping of the shared cache, document store and blob storage.** Those three are single
  shared instances, so their isolation depends on every key, filter and path carrying the tenant.
  ADR-0003 requires the skeleton to provide a helper for that rather than leave it to discipline;
  that obligation is tracked as roadmap step 6 work, because no module uses those stores yet.
  Until it is met, the isolation guarantee in this spec covers the relational store only.
- **Cross-tenant reporting.** Any feature that deliberately reads across tenants contradicts the
  isolation model and needs its own design.

## 4. User stories

### US-01: Query without tenancy code

**As a** module author
**I want** to read and write my module's data without writing anything about tenants
**So that** I cannot reach another tenant's data by forgetting something

### US-02: Serve a caller from their own tenant

**As an** API caller
**I want** my request answered from my own tenant's data
**So that** what I see is mine and nobody else's

### US-03: See isolation demonstrated

**As a** service engineer
**I want** isolation proven by a test that runs two tenants against real databases
**So that** I can trust the claim instead of taking it on faith

### US-04: Diagnose a refused request

**As an** operator
**I want** to see why a request was refused, without that reason reaching the caller
**So that** I can tell a misconfigured client from someone probing for tenants

### US-05: Run background work for a chosen tenant

**As a** module author
**I want** to state which tenant a background task acts for
**So that** work outside a request cannot act on the wrong tenant or on none

### US-06: Serve many tenants without degrading

**As an** operator
**I want** the service's resource use to stay bounded as tenants are added
**So that** growth does not end in an outage that only a restart clears

## 5. Acceptance criteria

### AC-01 (US-02) — happy path

**Given** an authorized API caller whose credential names an enabled tenant
**When** the caller asks for data their module holds
**Then** the system answers with that tenant's data only

### AC-02 (US-02) — error

**Given** an API caller whose credential names no tenant, names a tenant the registry does not
hold, or names a tenant that is not enabled
**When** the caller makes any tenant-scoped request
**Then** the system refuses the request, and its answer is the same in all three cases, revealing
nothing about which tenant identifiers exist

### AC-02b (US-02, US-04) — error, timing

**Given** one thousand refused requests naming unknown tenants and one thousand naming disabled
tenants, measured under the same conditions
**When** an observer compares the two median refusal times
**Then** they differ by no more than one millisecond, which is below the noise of a network round
trip and so carries no usable signal about which tenant identifiers exist

### AC-03 (US-02) — authorization

**Given** a deployment where the tenant is taken from the caller's signed credential
**When** a caller supplies a tenant identifier alongside that credential by any other means
**Then** the system ignores the supplied identifier and serves the tenant the credential names

### AC-04 (US-02) — authorization

**Given** a deployment that has deliberately enabled accepting the tenant from the request itself
**When** the service starts
**Then** it records that this is enabled, naming it as a setting that lets the caller choose the
tenant, so the choice is visible to anyone reading the service's own startup record

### AC-05 (US-02) — cross-context

**Given** a tenant that the registry does not list as enabled
**When** a request names that tenant, more than the registry's stated staleness window after it
was disabled
**Then** no module's data is reachable for it, whatever the caller's credential says. Within that
window the tenant may still be served, which is the accepted cost of not reading the registry on
every request; the window is stated in §6 and is the same figure operators are told to wait for
after disabling a tenant

### AC-06 (US-01) — happy path

**Given** a module author who has written a query with no mention of tenants
**When** that query runs for a caller of one tenant
**Then** it returns only that tenant's records, and the author wrote nothing to make that so

### AC-07 (US-05) — domain invariant

**Given** work that reads or writes a tenant's data
**When** it runs with no tenant established
**Then** the system refuses to carry it out and says that no tenant was established, rather than
choosing one

### AC-08 (US-05) — domain invariant

**Given** a tenant scope that is already serving one tenant
**When** anything attempts to change which tenant that scope serves
**Then** the system refuses, so a single scope can never serve two tenants

### AC-09 (US-05) — happy path

**Given** a module author with background work to run for several tenants
**When** they use the means the skeleton provides to run it per tenant
**Then** each tenant's work is carried out against that tenant's data, and a failure for one
tenant does not silently become work against another

### AC-10 (US-03) — happy path

**Given** two tenants with their own databases, each holding records of the same kind
**When** the isolation test asks for one tenant's records
**Then** the other tenant's records are absent from the answer, and the test fails if they are not

### AC-11 (US-04) — happy path

**Given** a request refused because its tenant could not be established
**When** the operator reads the service's own record of that refusal
**Then** it names which of the three reasons applied and which tenant identifier was attempted,
while the caller's answer still revealed none of it

### AC-12 (US-06) — error

**Given** a service serving many tenants over a long period
**When** tenants are added or disabled
**Then** the resources the service holds for tenants it is no longer serving are released, so its
use does not grow without limit

### AC-13 (US-02) — domain invariant

**Given** a registry that already places one tenant at a database
**When** anything writes a second tenant pointing at that same database
**Then** the store itself refuses the write, so two tenants can never be made to share one database
by a mistake in whatever provisions them

## 6. Non-functional requirements

| Aspect | Target | Measurement |
|---|---|---|
| Added latency p95 of establishing the tenant | ≤ 5 ms | difference between a tenant-scoped request and the liveness probe, which this spec defines as not tenant-scoped; measured in the load test |
| Added latency p99 of establishing the tenant | ≤ 20 ms | the same comparison, 99th percentile |
| Registry reads per request | ≤ 1, and 0 while the tenant is held in the cache | count of registry queries per request under a repeated-caller load |
| Registry staleness window | ≤ 60 s between a tenant being disabled and being refused | measured by disabling a tenant and timing until its requests are refused |
| Database connections held | ≤ 4 per tenant. One connection pool exists per tenant connection string and is shared by all that tenant's module contexts, so this is per tenant, not per context | connection count on the database server during a load test across 20 tenants |
| Tenants held in the cache | ≤ 20 by default, least-recently-used evicted beyond that. The default is chosen so that 20 tenants × 4 connections stays under a 100-connection server | cache size counter, asserted by a convention test |
| Serving more tenants than the default | documented as requiring either a raised server connection limit or a connection proxy; never silently exceeded | the convention test fails if the configured product exceeds the configured server limit |
| Retained contexts per tenant per module | ≤ 8 | the configured pool size, asserted by a convention test |
| Tenant resolution failures caused by the service itself | 0 across the isolation and load tests | test run output |
| Isolation test runtime | ≤ 60 s for the two-tenant suite | continuous integration job duration |

## 6.1 Security / privacy

- **Data classification:** confidential. Tenant data belongs to a customer and must not be visible
  to any other customer; tenant identifiers are themselves often customer names.
- **Personal data touched:** none added by this increment. It carries tenant identifiers and
  connection details; the connection details are credentials and must never be logged or returned.
- **AuthZ/AuthN impact:** the tenant becomes part of every data access decision. The tenant is read
  from the caller's signed credential. A deployment may enable taking it from the request instead;
  that setting lets the caller choose their tenant and must be named and recorded as such. Nothing
  else in this increment decides what a caller may do once their tenant is known.
- **Abuse cases:**
  - *Cross-tenant read by supplying another tenant's identifier*: ignored, because the signed
    credential wins; where request-supplied identifiers are deliberately enabled, the deployment
    carries that risk and the service records that it is enabled.
  - *Enumerating which tenants exist*: refused identically for missing, unknown and disabled, with
    no measurable timing difference between them.
  - *Reusing one unit of work for two tenants*: refused — a scope serves one tenant for its whole
    life.
  - *Exhausting the service by naming many tenants*: tenant entries are bounded and least-recently
    used entries are evicted, so unknown identifiers cannot grow the service's memory.
  - *Leaking a connection detail through an error or a record*: connection details are treated as
    credentials and never appear in anything a caller receives or an operator reads.
- **Security review:** Required. This increment creates the tenant isolation boundary, and its
  failure mode is silent.

## 7. Metrics / KPIs

- **Cross-tenant exposure of relational data** — baseline: 0, target: 0, sustained. Measured by the
  two-tenant isolation test staying green. It covers the relational store only; the shared cache,
  document store and blob storage are a declared non-goal of this increment.
- **Tenancy code written per module** — baseline: unknown, no module exists yet; target: 0 lines of
  tenant handling in a module's **query path**, measured by a convention test asserting that no
  module reads the tenant context from a handler or a repository. Entering a tenant scope for
  background work is the one sanctioned use and is excluded from the assertion, because US-05
  requires a module author to state which tenant such work acts for.
- **Requests refused because no tenant could be established** — **not measured in this repository;
  a post-adoption indicator.** Baseline: unavailable, nothing is deployed. Target, once a service
  built from this skeleton runs: under 0.1% of tenant-scoped requests over a rolling 7-day window.
  A rise means a client is misconfigured or someone is probing. The skeleton's obligation is to
  emit the signal, which AC-11 covers; the threshold belongs to whoever runs the service.
- **Time for a service engineer to add a module that reads tenant data** — baseline: not possible
  today, target: no step in the module checklist mentions tenancy, measured by the checklist in the
  conventions document.

## 8. Open questions

- [ ] Should the tenant-scoped key helper that ADR-0003 requires for the shared cache, document
  store and blob storage be built when the first module needs one, or earlier? Default now: when
  the first module needs one, which is roadmap step 6. — owner: Eugene Potashkin, due: before
  `sdd:specify` of roadmap step 6
- [ ] Is a 60-second registry staleness window acceptable for disabling a tenant, or does disabling
  need to take effect at once? Default now: 60 seconds, as stated in §6 and AC-05. — owner: Eugene
  Potashkin, due: before `sdd:design`
- [ ] Should a tenant whose database is unreachable fail its own requests only, or be treated as
  disabled until it recovers? Default now: its requests fail and nothing else changes. — owner:
  unassigned, due: before `sdd:design`
- [ ] Is 20 tenants a sensible default cache size for the skeleton, given that exceeding it needs a
  raised server limit or a connection proxy? Default now: 20, sized for a 100-connection server. —
  owner: unassigned, due: before `sdd:tasks`
