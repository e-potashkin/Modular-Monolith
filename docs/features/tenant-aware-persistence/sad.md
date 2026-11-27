---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead", "Security Lead"]
updated_at: "2026-11-27"
feature_size: "L"
target_surfaces: [backend-service]  # filled in §4 — subset of: backend-service | web-frontend | mobile-app | desktop-app | cli | worker | library-sdk. Read (never re-derived) by api/sequences/tasks/plan-tests/review → _shared/surfaces.md
---

# Software Architecture Document — tenant-aware-persistence

## 1. Introduction and goals

**Intent.** Give a service built from this skeleton the ability to serve a request on behalf of one
tenant, reading and writing only that tenant's data, without any module having to write code about
tenants. The tenant registry, the tenant context and the migration pass already exist; this
increment adds establishing the tenant on a request, the data access a module consumes, a way for
background work to say which tenant it acts for, and a test that demonstrates isolation rather than
asserting it in prose.

**Top-3 quality goals (1-liners; full scenarios in §10):**

1. **Isolation** — a unit of work can reach exactly one tenant's data, enforced by which database
   it connects to rather than by how its queries are written.
2. **Loud failure** — every path that cannot establish a tenant refuses, rather than choosing one;
   there is no quiet wrong answer.
3. **Bounded resource use** — what the service holds for tenants is governed by figures the service
   itself sets, and does not grow without limit as tenants are added.

**Stakeholders.** The first four are the roles defined in [`CONTEXT.md`](./CONTEXT.md); the last two
are approval roles, which the glossary records as such rather than as actors in the system.

| Role | Interest | Sign-off owner? |
|---|---|---|
| Module author | Writes handlers and a context; must not think about tenants | No |
| Service engineer | Starts a service from the skeleton; relies on it to make the wrong thing hard | No |
| Operator | Runs the service, sees refusals and connection pressure | No |
| API caller | Gets their own data and nobody else's | No |
| Tech Lead | Architecture approval | Yes |
| Security Lead | Approves the tenant isolation boundary; the specification requires a security review because the failure mode is silent | Yes |

<!-- Decision overrides (¶4) — populated by the critic resolution loop, empty otherwise. -->

## 2. Constraints

**Fixed by earlier decisions** — each is an accepted architecture decision record, not a choice
re-opened here:

| Constraint | Source |
|---|---|
| One database per tenant; isolation rides on the connection | [ADR-0003](../../adr/0003-database-per-tenant.md) |
| One schema per module, plus `core`; each module owns its migrations | [ADR-0004](../../adr/0004-module-owned-migrations.md) |
| The migration pass stops on a first-tenant failure, continues past a later one | [ADR-0006](../../adr/0006-migration-failure-policy.md) |
| One connection pool per tenant, built and sized by the service; data access objects created per unit of work and discarded, never pooled | [ADR-0007](../../adr/0007-per-tenant-data-source-not-context-pooling.md) |
| Target framework and the pinned free versions of the mediator and message-bus libraries | [ADR-0001](../../adr/0001-target-net-11.md), [ADR-0005](../../adr/0005-pin-free-library-versions.md) |

**Fixed by the repository's conventions** (`docs/architecture-map.md`): handlers return a result
object rather than throwing for expected failures; identifiers are application-generated and
time-sortable; module contexts are registered scoped; a module never reads another module's tables;
architecture tests enforce the boundaries that project references cannot.

**Fixed by the specification:** the tenant comes from the caller's signed credential, and a
request-supplied tenant is a fallback used only when the credential carries none; missing, unknown
and disabled tenants are refused indistinguishably; the registry may be up to 60 seconds stale.

**Out of scope here** (spec §3): provisioning tenants, authentication itself, authorization within
a tenant, relocating a tenant, cross-tenant reporting, and tenant scoping of the shared cache,
document store and blob storage.

## 3. Context and scope

The service is one deployable that serves several tenants. It depends on one database per tenant
for module data, a separate admin database holding the registry that lists the tenants, and — outside this
increment's scope but present in the system — a cache, a document store, a blob store and a message
broker. Callers reach it over HTTP with a signed credential.

```mermaid
C4Context
    title System context — tenant-aware persistence
    Person(caller, "API caller", "Authenticated client of the service, acting for one tenant")
    Person(operator, "Operator", "Runs the service and reads its signals")
    System(service, "Modular monolith service", "Serves requests for one tenant at a time, and migrates every tenant")
    System_Ext(idp, "Credential issuer", "Signs the credential that names the caller's tenant")
    SystemDb_Ext(registry, "Admin database", "Holds the tenant registry: which tenants exist, whether enabled, and where each one's data lives")
    SystemDb_Ext(tenantdbs, "Tenant databases", "One database per tenant, one schema per module")
    Rel(caller, service, "Calls, presenting a signed credential")
    Rel(operator, service, "Reads refusals, health and connection pressure")
    Rel(idp, caller, "Issues a credential naming a tenant")
    Rel(service, registry, "Reads which tenants exist and where")
    Rel(service, tenantdbs, "Reads and writes one tenant's data per unit of work")
```

**In scope:** establishing the tenant at the edge, the data access a module consumes, entering a
tenant scope outside a request, and demonstrating isolation.

**Out of scope:** everything listed under §2 above. The credential issuer is external and its
behaviour is assumed, not designed.

## 4. Solution strategy

**Target surface: `backend-service`.** One deployable reached over HTTP, with no user interface of
any kind. The migration mode is the same executable started with a different argument, not a second
surface. Recorded in the frontmatter; downstream stages read it rather than deriving it again.
This did not cross the blast-radius gate — it records what the brief and the architecture map
already fix — so it carries no decision record.

**The four decisions that shape this increment:**

1. **The tenant is established at the edge, in request handling, before routing.** One piece of
   middleware runs for every request; endpoints that are not tenant-scoped — the liveness and
   readiness probes — are named as exemptions. A module is not involved and therefore cannot
   forget. → [ADR-0008](./adr/0008-establish-the-tenant-in-middleware.md)
2. **A module gets tenant-aware data access from one registration call** naming its schema. The
   shared kernel wires the tenant's connections, the schema and the migrations history behind it.
   A module writes no tenancy code anywhere. → [ADR-0009](./adr/0009-one-registration-call-per-module-context.md)
3. **Background work enters a tenant scope through a runner**, which opens a fresh child scope per
   tenant, sets the tenant once in it, processes tenants sequentially and applies the failure
   policy of [ADR-0006](../../adr/0006-migration-failure-policy.md). Work that acts for a single
   tenant already named — a consumed message — will instead enter through a pipeline hook owned by
   infrastructure, specified here and built in the increment that adds the broker.
   → [ADR-0010](./adr/0010-per-tenant-runner-for-background-work.md)
4. **Connections are held per tenant and sized by the service**, with data access objects created
   per unit of work and discarded. Settled before this document and carried in unchanged.
   → [ADR-0007](../../adr/0007-per-tenant-data-source-not-context-pooling.md)

**Why this shape.** Each decision moves the chance of reaching the wrong tenant from something a
module author must remember to something they cannot express. Resolution happens where no module
runs; data access is wired by a call whose whole purpose is that the module writes nothing; and
background work has to name its tenant because the runner takes one. The two places a mistake is
still possible — a non-tenant endpoint nobody exempted, and a job that bypasses the runner — both
fail loudly rather than quietly, which is the property §1 names second.

## 5. Building block view

One declared surface, so one container: the service process. Inside it, the shared kernel holds
everything about tenants and every module depends on it; no module holds anything tenant-aware of
its own. The two datastores outside the process are the registry, which says which tenants exist,
and the tenant databases, one per tenant.

```mermaid
C4Container
    title Container view — tenant-aware persistence
    Person(caller, "API caller", "Acts for one tenant")
    Container_Boundary(service, "Modular monolith service") {
        Container(edge, "Request handling", "ASP.NET Core middleware", "Establishes the tenant for every request before routing, or refuses")
        Container(kernel, "Shared kernel tenancy", "C# library", "Tenant context, registry reader with its cache, per-tenant connection holder, per-tenant runner")
        Container(modules, "Modules", "C# libraries", "Handlers and one database context each, registered with a single call that wires tenancy")
        Container(migrate, "Migration mode", "Same executable, different argument", "Applies every module to every tenant database")
    }
    ContainerDb(registry, "Admin database", "PostgreSQL", "Holds the tenant registry. Not owned by any tenant, because the service cannot enumerate tenants from inside the databases it is enumerating")
    ContainerDb(tenantdbs, "Tenant databases", "PostgreSQL", "One per tenant, one schema per module, plus the platform schema")
    Rel(caller, edge, "Calls with a signed credential")
    Rel(edge, kernel, "Asks it to establish the tenant")
    Rel(kernel, registry, "Reads which tenants exist, at most once per request")
    Rel(edge, modules, "Routes to, only once a tenant is established")
    Rel(modules, kernel, "Asks for its own data access")
    Rel(kernel, tenantdbs, "Connects, one pool per tenant shared by that tenant's modules")
    Rel(migrate, registry, "Reads every enabled tenant")
    Rel(migrate, tenantdbs, "Applies each module's migrations")
```

**What each part is responsible for.**

| Building block | Responsibility | Why it is separate |
|---|---|---|
| Request handling | Establish the tenant, or refuse; exempt the probes | It is the only place a module cannot opt out of |
| Shared kernel tenancy | Hold the current tenant, read the registry, hold connections per tenant, run work per tenant | One implementation, so there is one thing to get right |
| Modules | Business behaviour and one context each | They must contain nothing tenant-aware, which is the test of the design |
| Migration mode | Walk tenants and modules | It runs when nothing else does, so it has no request to take a tenant from |

## 6. Runtime view

Flows are ordered to match §4. Participants are the building blocks §5 declares, so a reader can
follow a step straight to the block that performs it.

### F1 — A tenant-scoped request is served (US-01, US-02)

```mermaid
sequenceDiagram
    actor Caller
    participant Edge as Request handling
    participant Ctx as Tenant context
    participant Reg as Registry reader
    participant Pool as Connection holder
    participant Mod as Module handler
    participant Admin as Admin database
    participant Db as Tenant database

    Caller->>Edge: Request with a signed credential
    Edge->>Edge: Read the tenant from the credential
    alt No tenant in the credential and the request source is enabled
        Edge->>Edge: Read the tenant from the configured request field
    end
    Edge->>Reg: Look up the tenant
    alt Held and not expired
        Reg-->>Edge: The tenant, from memory
    else Not held or expired
        Reg->>Admin: Read the registry
        Reg-->>Edge: The tenant, or nothing
    end
    alt Missing, unknown, or not enabled
        Edge-->>Caller: Refused, identically in all three cases
    else Enabled
        Edge->>Ctx: Set the tenant for this scope, once
        Edge->>Mod: Route to the handler
        Mod->>Pool: Ask for this module's data access
        Pool->>Ctx: Which tenant is this scope for
        Pool->>Db: Connect through this tenant's pool
        Mod-->>Caller: That tenant's data
    end
```

**Why it is ordered this way.** The tenant is read from the credential first and the request field
only as a fallback, so enabling the fallback cannot move an authenticated caller. The registry
lookup happens before routing, so a request that will be refused never reaches a handler and its
refusal costs the same whatever it asked for. The tenant is set once, and the connection is chosen
from the scope rather than passed along, so a handler has no way to ask for another tenant's data.


### F2 — A request is refused, and what the operator sees (US-02, US-04)

```mermaid
sequenceDiagram
    actor Caller
    participant Edge as Request handling
    participant Reg as Registry reader
    participant Admin as Admin database

    Note over Caller,Admin: Precondition - the caller names no tenant, an unknown one, or a disabled one

    Caller->>Edge: Request
    Edge->>Edge: Read the tenant from the credential, then the configured field
    alt No tenant was supplied at all
        Note over Edge: Records internally - no tenant supplied
    else A tenant was supplied
        Edge->>Reg: Look up the tenant
        alt Held and not expired
            Reg-->>Edge: What is held
        else Not held or expired
            Reg->>Admin: Read the registry
            Reg-->>Edge: The tenant, or nothing
        end
        alt Unknown
            Note over Edge: Records internally - unknown tenant, with the identifier attempted
        else Not enabled
            Note over Edge: Records internally - disabled tenant, with the identifier attempted
        end
    end
    Edge-->>Caller: Refused, with nothing that distinguishes the three cases

    Note over Edge,Reg: Unknown and disabled take the same route through the registry, so their refusals cannot be told apart by timing
    Note over Caller,Edge: No tenant supplied is refused before the registry is consulted and may be faster - that reveals only what the caller already knows
```

### F3 — Background work runs for every tenant (US-05)

```mermaid
sequenceDiagram
    participant Job as Background job
    participant Runner as Per-tenant runner
    participant Reg as Registry reader
    participant Ctx as Tenant context
    participant Db as Tenant database

    Note over Job,Db: Precondition - the job has no tenant, because it has no request

    Job->>Runner: Run this work for every enabled tenant
    Runner->>Reg: List the enabled tenants
    Reg-->>Runner: The enabled tenants, in a fixed order

    loop For each tenant, one at a time
        Runner->>Ctx: Open a child scope and set this tenant, once
        Runner->>Db: Carry out the work for this tenant
        Note over Runner,Db: persists whatever the work writes, in this tenant's database only
        alt The work fails and no tenant has yet succeeded
            Runner-->>Job: Stop - treated as systemic, nothing else is attempted
        else The work fails after at least one success
            Runner->>Runner: Record the failure against this tenant and continue
        end
    end

    Runner-->>Job: Which tenants succeeded and which failed

    Note over Job,Db: If work reaches the data layer without having gone through the runner, no tenant has been established

    alt Work attempted with no tenant established
        Db-->>Job: Refused, saying no tenant was established
    end

    Note over Runner,Ctx: A scope serves one tenant for its whole life - the next tenant gets a new child scope, never a reassignment. Nothing chooses a tenant on the work's behalf
```

### F4 — A tenant is disabled, then released (US-02, US-06)

```mermaid
sequenceDiagram
    actor Caller
    participant Edge as Request handling
    participant Reg as Registry reader
    participant Admin as Admin database
    participant Pool as Connection holder

    Note over Caller,Pool: Precondition - the tenant was enabled and is being served. Whatever provisions tenants has just disabled it in the registry. That write is outside this service, so nothing here is notified
    Note over Reg,Admin: The service finds out only when its held entry expires

    alt Within the staleness window
        Caller->>Edge: Request
        Edge->>Reg: Look up the tenant
        Reg-->>Edge: Still held, still enabled
        Edge-->>Caller: Served, because the entry has not expired yet
    else After the entry expires
        Caller->>Edge: Request
        Edge->>Reg: Look up the tenant
        Reg->>Admin: Read the registry
        Reg-->>Edge: Not enabled
        Edge-->>Caller: Refused from now on
        Reg->>Pool: This tenant is no longer served
        Pool->>Pool: Wait for work already in flight to finish
        Pool->>Admin: Release this tenant's connections
    end

    Note over Pool,Admin: Release is triggered by the registry only - never by the tenant being idle, and never by a count being exceeded
```

### F5 — Which source names the tenant (US-02, US-04)

```mermaid
sequenceDiagram
    actor Caller
    participant Edge as Request handling
    participant Cfg as Configuration

    Note over Edge,Cfg: At startup the service reads whether a tenant may be taken from the request. When it may, the service records a warning that callers whose credential names no tenant can choose their own - that warning is the only signal an operator gets that the setting is on

    Caller->>Edge: Request
    alt The credential names a tenant
        Edge->>Edge: Use it, and ignore anything the request carries
    else The credential names none and the request source is enabled
        Edge->>Cfg: Which field carries the tenant
        Edge->>Edge: Use the tenant from that single field
    else The credential names none and the request source is not enabled
        Edge-->>Caller: Refused
    end

    Note over Caller,Edge: Enabling the request source can never move an authenticated caller, because a credential that names a tenant always wins
```

### F6 — The isolation test demonstrates separation (US-03)

```mermaid
sequenceDiagram
    participant Test as Isolation test
    participant Engine as Database engine
    participant Svc as Service
    participant DbA as Tenant A database
    participant DbB as Tenant B database

    Note over Test,DbB: Precondition - nothing exists. The test creates everything it needs and discards it

    Test->>Engine: Start an engine for this test only
    Test->>DbA: Create and migrate tenant A
    Test->>DbB: Create and migrate tenant B
    Test->>Svc: Register both tenants

    Test->>Svc: Acting as tenant A, store a record
    Note over Svc,DbA: persists the record in tenant A's database only

    Test->>Svc: Acting as tenant B, list records of that kind
    Svc->>DbB: Read
    Svc-->>Test: Tenant B's records

    alt Tenant A's record is absent
        Test->>Test: Pass
    else Tenant A's record is present
        Test->>Test: Fail - isolation is broken
    end

    Test->>Engine: Discard everything

    Note over Test,Engine: A shared or long-lived database would not show this - only separate databases created for the test exercise the separation itself
```


### Coverage

**Use-case pass — every §4 user story is realized by at least one flow.**

| User story | Flows |
|---|---|
| US-01 Query without tenancy code | F1 |
| US-02 Serve a caller from their own tenant | F1, F2, F4, F5 |
| US-03 See isolation demonstrated | F6 |
| US-04 Diagnose a refused request | F2, F5 |
| US-05 Run background work for a chosen tenant | F3 |
| US-06 Serve many tenants without degrading | F4 |

**Acceptance-criterion pass — every §5 criterion is shown by a flow, a branch, or an explicit
non-runtime exclusion.**

| AC | Shown by |
|---|---|
| AC-01 happy path | F1, main path |
| AC-02 refused identically | F2, the three branches converging on one answer |
| AC-02b refusal timing | F2, the two closing notes |
| AC-03 credential wins | F5, first branch |
| AC-04 request source as fallback | F5, second branch |
| AC-04b startup warning | F5, opening note |
| AC-05 disabled tenant unreachable | F4, the after-expiry branch |
| AC-06 module query without tenancy code | F1, the module's data access step |
| AC-07 work with no tenant refuses | F3, the no-tenant-established branch |
| AC-08 a scope serves one tenant | F3, the closing note and the per-tenant child scope |
| AC-09 per-tenant background work | F3, the loop and its failure branches |
| AC-10 isolation demonstrated | F6, the pass and fail branches |
| AC-11 operator sees the reason | F2, the three internal record notes |
| AC-12 resources released | F4, the release steps |
| AC-13 two tenants cannot share a database | **Non-runtime.** Enforced by a constraint in the registry itself, not by anything this service executes at runtime. Its verification is a test against the store, named in §10 |

**Flagged for `design` / `data-model`.** Every participant drawn is a building block §5 declares;
what the service records for an operator is shown as a note rather than as a participant, because
it is output rather than a component. The persist notes in F3 and F6 are the only writes drawn, and
both are module data inside a tenant database, so this section gives `data-model` no new entity to
index — the one thing it does give is that every read and write is reached through a connection
chosen per tenant, which is a connection-level concern rather than a schema one.

## 7. Deployment view

The service runs as one or more identical copies. The migration mode is the same image started with
a different argument, run to completion before a new version begins serving — as a job that must
succeed, not as part of a copy starting up, because several copies starting at once would each try
to migrate.

| Element | Where it runs | Notes |
|---|---|---|
| Service copies | one or more, identical | Each holds its own connections; the per-tenant figure is per copy |
| Migration mode | one run, before the rollout | Must finish successfully or the rollout does not proceed |
| Admin database | one | Every copy reads it. An outage refuses every tenant NOT currently held; tenants whose entries are still within the staleness window keep being served until those expire |
| Tenant databases | one per tenant | Reached only from a tenant scope |

**The number that does not survive this picture.** Connections per tenant are bounded per copy, and
no copy knows how many others exist, so the real figure is the per-tenant bound multiplied by the
number of copies running. Q11 states the capacity rule that accounts for this; the only bound that
holds across every copy is a limit set on the database itself when a tenant is provisioned, which
is out of scope here and named in §11.

## 8. Crosscutting concepts

- **Refusal.** A request whose tenant cannot be established is refused before routing, identically
  for missing, unknown and disabled. What distinguishes them is recorded for the operator and never
  returned to the caller.
- **Errors.** Expected failures are returned as results, not thrown, following the repository
  convention. Being unable to establish a tenant is not an expected failure of a handler — it is a
  refusal at the edge, and no handler sees it.
- **Tenant scope.** One scope serves one tenant for its whole life. Scopes may nest, and a child
  may serve a different tenant; that is how work for several tenants is carried out. Nothing uses
  ambient state for this, because ambient tenant state is documented as leaking across jobs on a
  reused worker.
- **Staleness.** The registry is not read on every request. An entry expires a fixed time after it
  was written, never extended by use, so a busy tenant expires on the same schedule as an idle one.
- **Connections.** One pool per tenant, shared by that tenant's modules, built by the service so
  its size is the service's own figure rather than whatever registered the tenant. Released when a
  tenant is disabled or moved, never on idleness or on a count. The trigger is a held entry
  expiring and the registry being re-read — which happens whether or not anything is asking for
  that tenant, so a tenant that has gone quiet is still noticed. Each copy detects on its own
  schedule.
- **Observability.** A refusal records the reason and the attempted identifier. Connection pressure
  is observed on the database server rather than inferred from the service, because the service
  only knows its own copy.
- **Secrets.** A tenant's location is a credential. It is never logged, never returned, and never
  used as a cache key in anything a human reads.

## 9. Architecture decisions

**Taken in this increment:**

| ADR | Decision | Status |
|---|---|---|
| [0008](./adr/0008-establish-the-tenant-in-middleware.md) | Establish the tenant in request handling, before routing | Accepted |
| [0009](./adr/0009-one-registration-call-per-module-context.md) | Give a module tenant-aware data access through one registration call | Accepted |
| [0010](./adr/0010-per-tenant-runner-for-background-work.md) | A runner for work across tenants, a pipeline hook for work within one | Accepted |

**Inherited, and binding here** — repository-level decisions this increment implements rather than
revisits: [0003](../../adr/0003-database-per-tenant.md) database per tenant,
[0004](../../adr/0004-module-owned-migrations.md) module-owned migrations,
[0006](../../adr/0006-migration-failure-policy.md) migration failure policy,
[0007](../../adr/0007-per-tenant-data-source-not-context-pooling.md) per-tenant connection pool.

## 10. Quality requirements

Numbers come verbatim from the specification; nothing here is rounded or invented. Most rows source
the specification's §6; Q8 sources its §5 AC-02b, which is where the refusal-timing figures live.

| # | Scenario | Target | How it is verified |
|---|---|---|---|
| Q1 | **When** a tenant-scoped probe and the liveness probe are called alternately with the tenant already held, **then** the per-request difference between the i-th pair is the cost of establishing a known tenant | p95 ≤ 5 ms, p99 ≤ 20 ms | Load test differencing alternating pairs, warm sample, percentiles taken over the differences |
| Q1b | **When** each tenant is named once so every request is a first one, **then** the difference includes the registry read | p95 ≤ 50 ms | The same alternating pairing, cold sample. Mostly registry latency, which the service does not control — stated so the cold path is bounded rather than hidden |
| Q2 | **When** a caller repeats requests for one tenant, **then** the registry is not read again while the tenant is held | ≤ 1 registry read per request, 0 while held | Count of registry queries under a repeated-caller load |
| Q3 | **When** a tenant under sustained traffic is disabled, **then** it stops being served | ≤ 60 s | Disable a busy tenant, time until refusal |
| Q4 | **When** a tenant is registered with a location asking for 50 connections, **then** the service still holds no more than its own figure | ≤ 4 per tenant per copy | Register such a tenant, drive concurrent load, read the server's connection count |
| Q5 | **When** one tenant is driven with 8 concurrent operations, **then** work waits rather than opening more connections | waits, then fails after 15 s | Load test observing waiting rather than growth |
| Q6 | **When** traffic for a tenant stops, **then** its connections are returned without evicting it | 0 within 70 s | Server connection count 70 s after traffic stops |
| Q7 | **When** 1000 identifiers the registry does not list at all are named, **then** nothing is retained for any of them | 0 retained, 0 connections | Test naming 1000 identifiers absent from the registry |
| Q8 | **When** unknown and disabled tenants are each refused 1000 times, **then** their median refusal times are indistinguishable (source: spec §5 AC-02b, not §6) | ≤ 1 ms apart | Timing comparison over both populations |
| Q9 | **When** the isolation test runs two tenants against databases it creates and discards, **then** neither sees the other's records | test fails if it does | The two-tenant isolation suite, ≤ 60 s |
| Q10 | **When** the isolation and load tests run, **then** no request is refused for a reason internal to the service | 0 | Test run output |
| Q11 | **When** capacity is planned, **then** the rule holds: `((concurrently active tenants per copy × 4) + 2) × copies + 4` | ≤ 80% of the server's limit | A documented capacity rule plus an alert on the server's own connection count; not enforced at startup, because one copy cannot know how many others run |
| Q12 | **When** that rule cannot be satisfied, **then** a multiplexing connection proxy and a per-database connection limit become necessary | the threshold is computed from the rule and the deployment's own server limit, never quoted as a fixed figure | The conventions document states the rule and both measures |

## 11. Risks and technical debt

| # | Risk or debt | Severity | Owner | Due |
|---|---|---|---|---|
| R1 | No connection bound holds across copies of the service. The per-tenant bound times the copy count is the real figure, and no copy knows that count; Q11 states the capacity rule that accounts for it. The only true bound is a limit set on the database when a tenant is provisioned, which this increment does not do | High | Eugene Potashkin | Before the service is run with more than one copy |
| R2 | The outbox under database-per-tenant has few precedents. Most comparable frameworks do not support it; the one substantial implementation runs a dispatcher per tenant database pinned to a single node. The platform schema already holds an outbox table in every tenant database, so this must be solved before messaging ships | High | unassigned | Before roadmap step 4 |
| R3 | The exemption list for non-tenant endpoints lives in the host. A new probe that nobody exempts is refused until someone notices | Medium | unassigned | Before roadmap step 3 |
| R4 | The pipeline hook for consumed messages is specified but unbuilt, so ADR-0010 is half-implemented until the broker arrives | Medium | unassigned | Before roadmap step 4 |
| R5 | Tenant scoping of the shared cache, document store and blob storage is a declared non-goal, so the isolation guarantee covers the relational store only | Medium | Eugene Potashkin | Before roadmap step 6 |
| R6 | **Decided at this stage.** The skeleton promises a per-tenant bound it enforces per copy, plus the capacity rule of Q11 and Q12; it does not promise a bound across copies. Accepted consequence: capacity is a calculation an operator performs, not a ceiling the service refuses to exceed | Medium | Eugene Potashkin | Closed |
| R7 | **Decided at this stage.** 60 seconds between disabling a tenant and it ceasing to be served is accepted. Consequence: a tenant disabled for cause keeps being served for up to a minute, which is stated in AC-05 rather than hidden | Medium | Eugene Potashkin | Closed |
| R8 | **Decided at this stage.** A tenant whose database is unreachable fails only its own requests; it is not treated as disabled. Accepted consequence: such a tenant is retried on every request, each attempting a connection, rather than being taken out of service by a transient fault | Medium | Eugene Potashkin | Closed |
| R9 | **Open question** — should the tenant-scoped key helper the shared stores need be built when the first module needs one? Default: yes, at roadmap step 6 | Open question | Eugene Potashkin | Before roadmap step 6 |

## 12. Glossary

Canonical, in [`CONTEXT.md`](./CONTEXT.md) beside this document. Terms used here and defined there:
tenant, tenant registry, tenant scope, tenant-scoped operation, enabled tenant, registry staleness
window, per-tenant runner, module, admin database. Roles: service engineer, module author,
operator, API caller.
