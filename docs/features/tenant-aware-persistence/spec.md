---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead", "Security Lead"]
updated_at: "2026-11-27"
feature_size: "L"
---

> **This feature is not part of the skeleton.** On 2026-11-27 tenancy was taken out: it reaches a
> service as a package rather than as copied scaffolding, and the tenant registry belongs to
> whatever provisions tenants rather than to a service that only reads it
> — [ADR-0011](../../adr/0011-tenancy-is-not-part-of-the-skeleton.md).
>
> The implementation is complete and green on the branch `feature/tenant-aware-persistence`, along
> with a later version of this specification, five further ADRs, an independent review and a survey
> of how the field handles tenancy. That branch is the reference a multi-tenancy package would be
> built from. What follows is the specification as it stood on this line of development; read the
> branch's copy for the current one.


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

The service holds one set of connections per tenant, shared by all of that tenant's modules, and it
decides how large that set may be rather than inheriting the figure from whatever registered the
tenant. Data access objects themselves are created fresh for each piece of work and thrown away;
nothing is recycled between tenants, because an object carried from one tenant's work to another's
is the failure this increment exists to prevent.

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
trip and so carries no usable signal about which tenant identifiers exist. A request naming no
tenant at all is refused before the registry is consulted and may be measurably faster: that
reveals only that the caller supplied nothing, which the caller already knows, and equalising it
would mean paying a lookup on every anonymous request

### AC-03 (US-02) — authorization

**Given** any deployment, whether or not it accepts a tenant from the request
**When** the caller's signed credential names a tenant and the request also carries one
**Then** the system serves the tenant the credential names and ignores the one the request carries,
so enabling the request as a source can never move an authenticated caller to another tenant

### AC-04 (US-02) — authorization

**Given** a deployment that has deliberately enabled accepting the tenant from the request
**When** a caller whose credential names no tenant supplies one in the single request header whose
name configuration fixes — a header and nothing else, so the surface is one field rather than a
family of places
**Then** the system serves that tenant, and this is the only circumstance in which a tenant
supplied by the caller is used

### AC-04b (US-02, US-04) — authorization

**Given** a deployment that has enabled accepting the tenant from the request
**When** the service starts
**Then** it records a warning that callers without a tenant in their credential may choose their
own tenant, so the condition is visible in the service's own startup record rather than only in
whatever configured it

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
**When** anything attempts to change which tenant that same scope serves
**Then** the system refuses, so one scope serves one tenant for its whole life. A new child scope
may serve a different tenant, which is how work for several tenants is carried out; the rule binds
one scope, not the chain of scopes it sits in

### AC-09 (US-05) — happy path

**Given** a module author with background work to run for several tenants
**When** they run it through the skeleton's per-tenant runner — either the entry point that takes
the tenants they name, or the one that covers every enabled tenant, each named so the call site
says which it is — and the runner opens one child scope per tenant and processes tenants one at a
time
**Then** each tenant's work is carried out against that tenant's data; a failure before any tenant
has succeeded stops the run as systemic, a failure after at least one success is recorded and the
run continues, and the run reports which tenants succeeded and which failed — the same policy the
migration pass already follows, so there is one failure rule to learn rather than two

### AC-10 (US-03) — happy path

**Given** two tenants, each with its own database on a database engine the test starts and throws
away, holding records of the same kind
**When** the isolation test asks for one tenant's records
**Then** the other tenant's records are absent from the answer, and the test fails if they are not.
A shared or long-lived database does not satisfy this: the point is to exercise the separation
itself, which only separate databases created for the test can show

### AC-11 (US-04) — happy path

**Given** a request refused because its tenant could not be established
**When** the operator reads the service's own record of that refusal
**Then** it names which of the three reasons applied and which tenant identifier was attempted,
while the caller's answer still revealed none of it

### AC-12 (US-06) — error

**Given** a service serving many tenants over a long period
**When** a tenant's held entry expires and the service re-reads the registry, finding the tenant no
longer enabled or placed at a different location
**Then** the connections that copy of the service was holding for that tenant are released once
work already in flight for it has finished, and that copy then holds none for it. Expiry triggers
the re-read whether or not anything is asking for that tenant, so a tenant that has gone quiet is
still noticed; the deadline is therefore the staleness window plus one registry read. Releasing is
never triggered by a tenant merely being idle or by a count being exceeded: an idle tenant's
connections are already returned without releasing anything, and releasing underneath work in
flight is how a service breaks requests it had already accepted. Each copy detects and releases on
its own schedule, so the criterion is about one copy, not the fleet

### AC-13 (US-02) — domain invariant

**Given** a registry that already places one tenant at a database
**When** anything writes a second tenant whose stored location, compared as text after lowercasing
the host and the database name and filling in the default port, equals an existing tenant's
**Then** the registry itself refuses the write, whoever is making it, so two tenants can never be
made to share one database by a mistake in whatever provisions them. The comparison is textual on
purpose: it can live in the store and therefore hold against every writer, which name resolution
could not. Its cost is that two different host names for one server still both insert — a limit
recorded rather than closed. This increment adds that constraint to the registry even though it
does not otherwise write to it, because the constraint is what makes every other criterion here
meaningful

## 6. Non-functional requirements

| Aspect | Target | Measurement |
|---|---|---|
| Added latency p95 of establishing an already-held tenant | ≤ 5 ms | the two probes are called alternately and the i-th pair differenced; the 95th percentile is taken over those per-request differences, not as a difference of two percentiles. The sample is taken with the tenant already held, so this measures establishment and not a registry read |
| Added latency p99 of establishing an already-held tenant | ≤ 20 ms | the same two probes, the same alternating pairing and the same warm sample, 99th percentile |
| Added latency p95 of establishing a tenant not currently held | ≤ 50 ms | the same pairing, with each tenant named once so every request is a first one. This figure is mostly the registry read, which the service does not control; it is stated so the cold path is bounded rather than hidden behind the warm one |
| Registry reads per request | ≤ 1, and 0 while the tenant is held in the cache | count of registry queries per request under a repeated-caller load |
| Registry staleness window | ≤ 60 s between a tenant being disabled and being refused. The entry expires 60 s after it was written, not 60 s after it was last used — a continuously busy tenant must expire on the same schedule as an idle one, or a disabled tenant with traffic would never be refused | measured by disabling a tenant that is under sustained traffic and timing until its requests are refused |
| Connections held per tenant, per process | ≤ 4, and the figure is the service's, not the registry's. Before using a registered location the service overwrites every pooling setting it depends on — maximum size, minimum size, idle lifetime and acquisition timeout — so a location that sets any of them cannot change the service's behaviour. Minimum size is 0 and idle lifetime is under 70 s, which is what makes the idle row hold | a test registering a tenant whose location asks for 50 connections and a non-zero minimum, then asserting the database shows at most 4 for it under load and 0 once idle |
| Concurrency per tenant, per process | work beyond 4 concurrent database operations for one tenant waits, then fails after 15 s rather than opening a fifth connection | a load test driving 8 concurrent operations for one tenant and observing waiting rather than growth |
| Connections held for an idle tenant | 0 within 70 s of its last use. The tenant's held entry and its pool have different lifetimes: the entry expires on its own schedule, while the pool persists until the tenant is disabled or moved. Connections reaching 0 is the pool emptying, not the pool being disposed, so this holds whether or not the entry has expired by then | connection count on the database server 70 s after traffic for a tenant stops, asserted without disabling the tenant |
| Tenants held at once | no ceiling imposed by the service — the number is whatever the registry enables. Exactly 0 is held for any identifier the registry does not list at all, however many are named. A tenant the registry lists but has disabled may still be held until its entry expires; that is the staleness window, not a breach of this row | a test naming 1000 identifiers absent from the registry and asserting 0 are retained and 0 connections opened |
| Headroom against the server's connection limit | `((concurrently active tenants per copy × 4) + 2) × number of copies + 4 ≤ 80% of the server's limit`. The 2 is the registry's own connections per copy; the 4 is the migration pass, which runs once and not per copy. The grouping is as written. When the rule cannot be satisfied, a connection proxy that multiplexes becomes necessary, together with a per-database connection limit set when a tenant is provisioned — the only bound that holds across every copy. No worked example is given on purpose: a deployment computes its own threshold, because a quoted figure outlives the arithmetic that produced it | a documented capacity rule plus an alert on the server's own connection count. Not enforced at startup, because one copy cannot know how many others are running; the conventions document states the rule and both escape measures |
| Isolation test runtime | ≤ 60 s for the two-tenant suite | continuous integration job duration |
| Tenant resolution failures caused by the service itself | 0 across the isolation and load tests | test run output |

## 6.1 Security / privacy

- **Data classification:** confidential. Tenant data belongs to a customer and must not be visible
  to any other customer; tenant identifiers are themselves often customer names.
- **Personal data touched:** none added by this increment. It carries tenant identifiers and
  connection details; the connection details are credentials and must never be logged or returned.
- **AuthZ/AuthN impact:** the tenant becomes part of every data access decision. It is read from
  the caller's signed credential, which always wins. A deployment may additionally enable a single
  configured place in the request as a source, used only when the credential names no tenant; that
  setting lets an otherwise-anonymous caller choose a tenant, and the service warns at startup when
  it is on. Nothing else in this increment decides what a caller may do once their tenant is known.
- **Abuse cases:**
  - *Cross-tenant read by supplying another tenant's identifier*: ignored whenever the credential
    names a tenant, in every deployment. Where accepting a tenant from the request is enabled, it
    applies only to callers whose credential names none, and the service records a warning at
    startup that it is enabled.
  - *Enumerating which tenants exist*: unknown and disabled tenants are refused identically and
    within one millisecond of each other, so neither the answer nor its timing says which
    identifiers exist. A request naming no tenant may be refused faster, which tells a caller only
    that they supplied nothing.
  - *Reusing one unit of work for two tenants*: refused — a scope serves one tenant for its whole
    life.
  - *Exhausting the service by naming many tenants*: an identifier that is not an enabled tenant is
    never retained and never causes a pool to be built, so naming unknown tenants cannot grow the
    service's memory however many are named. Enabled tenants are not capped — their number is
    whatever the registry enables — and an idle one costs an empty pool.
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
- [ ] Is 60 seconds an acceptable delay between disabling a tenant and it stopping being served,
  or must disabling take effect at once? Default now: 60 seconds, expiring from when the entry was
  cached. The expiry kind is settled; only the figure is open. — owner: Eugene Potashkin, due:
  before `sdd:design`
- [ ] Should a tenant whose database is unreachable fail its own requests only, or be treated as
  disabled until it recovers? Default now: its requests fail and nothing else changes. — owner:
  unassigned, due: before `sdd:design`
- [ ] Should the skeleton promise a connection bound it enforces inside one process, accepting that
  holding fewer tenants means reconnecting constantly, or a per-tenant bound plus a documented
  capacity rule, with a connection proxy as the path beyond it? Default now: the per-tenant bound
  and the capacity rule, which is what every implementation examined does. — owner: Eugene
  Potashkin, due: before `sdd:design`
