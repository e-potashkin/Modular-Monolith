---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead", "Security Lead"]
updated_at: "2026-11-28"
feature_size: "L"
target_surfaces: [backend-service]  # filled in §4 — subset of: backend-service | web-frontend | mobile-app | desktop-app | cli | worker | library-sdk. Read (never re-derived) by api/sequences/tasks/plan-tests/review → _shared/surfaces.md
---

# Software Architecture Document — orders-write-side

> **Upstream:** [spec](./spec.md) · [glossary](./CONTEXT.md) · [ADRs](./adr/)
> C4 Context (L1) is inline in §3; C4 Container (L2) is inline in §5. The numbers in §10 are
> quoted from `spec.md` §6 unless a line names another source.

## 1. Introduction and goals

**Intent.** This feature replaces the Orders module's generated sample slice with a real write
side, and adds to the shared kernel the in-module domain-event dispatcher its abstractions have
declared since the kernel was written. The module models one aggregate — an order owning a
read-only collection of order lines, built through a static factory, moving through
`placed → confirmed | cancelled` where every move is a named method guarded by a predicate on the
aggregate itself and raising a domain event. Placing an order is retry-safe through the natural
business key *caller reference*. One query ships beside the write side — fetch one order by its
identifier — so the module can be demonstrated end to end. The audience is two: the **calling
service** that uses the module over HTTP, and the **module author** who reads it to learn what
`AGENTS.md` states in prose.

**The example models no owner.** An order belongs to nobody, and the module reads no caller
identity, no claim and no user, and requires no authentication at all. That is everything the module
knows about it. This is `spec.md` §1 ¶4's decision, carried here unchanged and visible in every
section below: it is why §3 draws no identity flow, why §5 adds no caller-identity component, and
why §4 holds no authorization decision.

**Top-3 quality goals (1-liners; full scenarios in §10):**

1. **Correctness under concurrency** — a retried or raced command never yields a second order, and
   of two lifecycle transitions racing on one order exactly one takes effect.
2. **Exemplarity** — the module is the worked reference for the five conventions this repository
   states in prose, and no file under `src/` or `shared/` is still marked as a sample.
3. **Recoverability of post-commit work** — a domain-event handler that fails after the unit of
   work commits is recorded on the order, reported to the calling service and finished by a retry,
   never silently lost.

**Stakeholders.**

| Role | Interest | Sign-off owner? |
|---|---|---|
| Calling service | Places, confirms, cancels and reads back orders over the service's HTTP surface | No |
| Module author | Copies this module as the convention reference before writing their own | No |
| Skeleton maintainer | Owns the shared-kernel domain-event dispatcher this feature adds | No |
| Operator | Runs the migration pass before traffic is served | No |
| Tech Lead | SAD approval | Yes |

**Decision override: the in-module domain-event dispatcher is built here rather than in roadmap
step 5** — rationale: step 5's first act is to translate a domain event into an integration event,
which presumes a dispatcher that does not exist. Building the synchronous half here leaves step 5
with one job instead of two. The cost — the dispatcher ships with no module consuming its own
events — is accepted knowingly and carried as a §11 risk. Source: `spec.md` §1 ¶6.

**Decision override: the order has no owner and the module reads no caller identity** — rationale:
the only issuer of an identity in this repository is a test stand-in scheme, and an ownership rule
evidenced only against a stand-in teaches a pattern a module author cannot copy with confidence.
The cost is accepted and named: the module demonstrates five conventions rather than six, and how
an authorization decision is reached is left to the service that chooses an authentication scheme.
**The module goes one step further and requires no authentication either** (`spec.md` AC-10): every
Orders endpoint carries `[AllowAnonymous]`, because the skeleton registers no scheme and an example
nobody can call teaches nothing. The shared `ApiController` keeps `[Authorize]`, so the closed
default a module author inherits is untouched. Source: `spec.md` §1 ¶4, §3 and AC-10.

## 2. Constraints

**Technical.**

- .NET 11 / C#; ASP.NET Core with controllers, not minimal APIs.
- EF Core 11 over PostgreSQL via Npgsql. One `DbContext` per module, registered **scoped, never
  pooled**. Module-owned migrations; one schema per module plus `core`; each context's
  migrations-history table in its own schema.
- `MediatR` pinned at exactly **12.5.0** and `MassTransit` at **8.x** — both below the commercial
  licence line (ADR-0005, repository-level). Neither pin may be raised by this feature.
- `ErrorOr` for handler results; `FluentValidation` run as a mediator pipeline behaviour.
- TUnit with `TUnit.Assertions`, NSubstitute, Testcontainers, Respawn.
- StyleCop through `StyleCop.ruleset` with `TreatWarningsAsErrors` — a style violation fails the
  build.
- The domain layer references neither the mediator nor the ORM; an architecture test enforces it.
- **No new external system and no new NuGet package.** `spec.md` §6 sets *0 new external
  dependencies*, measured as the count of probes on the readiness health check. This SAD widens it
  to packages as well: a skeleton's example module must not impose a dependency on every service
  generated from it. The consequence is concrete and is a named decision driver in §9's ADRs — the
  clock comes from `TimeProvider` in the base class library, the domain-event dispatcher is written
  here over MediatR's existing `IPublisher`, and concurrency uses what EF Core and Npgsql already
  provide. Raising this constraint later is a deliberate, reviewable change, not an oversight.

**What the brownfield scan found that constrains this design.** The paths below are what exists
today, and each one shapes a decision in §4 or §5.

| Found in the repository today | Consequence for this feature |
|---|---|
| `AggregateRoot.DomainEvents` and `ClearDomainEvents()` exist; `DomainEventNotification<TDomainEvent>` and `IDomainEventHandler<T>` exist; **nothing publishes them** | The dispatcher is net-new. The MediatR wrapper shape is already fixed by the existing types |
| `OrdersDbContext` **implements** `IUnitOfWork` directly and does not override `SaveChangesAsync`. There is no `SaveChangesInterceptor`, no transaction wrapper and no decorator around `SaveChanges` anywhere in the shared kernel | Two hook points exist in the code as it stands — see §4. ADR-0001 weighs a third, a shared base unit-of-work class, which does not exist here and would have to be introduced |
| `IRepository<TAggregate>` exposes `GetByIdAsync`, `Add`, `Remove` and nothing else | Retry-safe placement needs a lookup by natural key that does not exist yet |
| No `ICurrentUser`, no `IHttpContextAccessor` wrapper, no `User.FindFirst` anywhere in `src/`, `shared/` or the tests | Nothing to build and nothing to change: the module reads no identity (§1 ¶2) and requires no authentication (AC-10), so it has no authorization surface at all. The shared `ApiController`'s `[Authorize]` stays as the default a real endpoint inherits |
| No `IsRowVersion`, `xmin`, `RowVersion`, `ConcurrencyToken` or `DbUpdateConcurrencyException` anywhere. Nothing catches a unique-violation either | Optimistic concurrency is net-new, with no in-repo precedent to copy |
| `ApiController.Problem(...)` maps **only `errors[0]`** unless every error is `Validation`; the all-validation path puts the code in the model-state key rather than the `code` extension | A handler returning several errors loses all but the first — carried as a §11 risk |
| `core.OutboxMessage` exists (`Id, Type, Payload, OccurredOn, ProcessedOn?, Error?`) with no writer, no dispatcher and no attempt counter | The AC-13b unfinished-follow-up marker must not masquerade as the outbox |
| 18 live files under `src/` and `shared/` carry `// SAMPLE: delete this file` | Matches `spec.md` §7's baseline of 18 exactly |

**Organisational.**

- Feature size **L**, route **full** (from `.size` / `.route`).
- No calendar deadline — the skeleton serves no production traffic, so a date would be arbitrary.
- One maintainer with Tech Lead review; security review required (below).
- Schedule pressure is structural rather than calendar: roadmap steps 5 and 6 are blocked behind
  this step, and because it now touches the shared kernel it is **no longer parallel-safe with
  step 5**.

**Conventions.**

- [`AGENTS.md`](../../../AGENTS.md) is the short rule set; the reasoning lives in
  [`.claude/rules/`](../../../.claude/rules/) — `csharp.md`, `dotnet.md`, `system-design.md`,
  `database.md`, `testing.md`, `performance.md`, `security.md`. Where the two disagree, `AGENTS.md`
  wins.
- Identifiers are GUID version 7 from `Guid.CreateVersion7()`, generated in the application, never
  by the database.
- Handlers return `ErrorOr<T>`; no exceptions for expected failures. Status-code mapping happens in
  `ApiController`, never in a module.
- Extension methods are C# 14 extension blocks.
- A module keeps its tests inside its own folder, `src/Modules/<Module>/tests/`.
- No employer, vendor, product or internal-path names in code, comments, commits or documents.

**Regulatory / external.**

- No regulatory regime applies. Data classification is **internal**; no personal data, no payment
  data, no regulated data (`spec.md` §6.1). An order holds identifiers, quantities, a
  caller-supplied reference and timestamps.
- **Security review is required** — the feature persists new data behind new public endpoints, and
  it deliberately ships an example with no ownership rule. A reviewer confirms that the decision is
  stated where a module author will read it rather than discovered later (`spec.md` §6.1).

## 3. Context and scope

The service records orders on behalf of calling services. A calling service places an order, then
confirms or cancels it and reads it back. The service owns the order and its lines, and owns no
other part of the business: the products an order names are identifiers from a context this
repository does not contain, stored unresolved. An order belongs to nobody — the module models no
owner (§1 ¶2).

**The trust boundary.** Everything outside the service is untrusted. The caller reference and the
product identifiers arrive in the request body and are validated for shape only — never resolved
against anything. **The service enforces no trust boundary of its own at all** (AC-10): every
Orders endpoint carries `[AllowAnonymous]`, so anyone who can reach the service can act on any
order. There is no authentication to pass and no authorization decision to make, because the module
reads no identity to decide about. The practical consequence is that **this example must not be
deployed anywhere it can be reached** — it is a skeleton's worked example, not a service. The
deployment's authentication scheme is therefore no longer an external system this feature depends
on; the shared `ApiController` keeps `[Authorize]` for the endpoints a module author writes, and a
service built from this skeleton supplies its own scheme then.

<!-- brownfield: .NET 11 modular monolith; the Orders module exists as a generated sample (18 files marked `// SAMPLE: delete this file`); SharedKernel declares the domain-event abstractions but nothing dispatches them; no authentication scheme is registered, the sample endpoint already opts out with `[AllowAnonymous]`, and nothing anywhere reads a claim; no optimistic concurrency anywhere. -->

**External systems (in / out):**

| Actor or system | Type | Interaction |
|---|---|---|
| Calling service | System (external) | Places, confirms, cancels and reads back orders over HTTP. In this repository it is whatever the integration tests drive |
| Operator | Person (external) | Runs the migration pass before traffic is served, through the host's `migrate` start mode |
| Application database | System (external process) | PostgreSQL. Holds the `orders` schema and the platform's `core` schema |
| Module author | Person (external) | Reads the module as the convention reference. Does not interact with the running service — the audience for the code, not for the API |

**Deliberately outside this context.** No message broker, no second module and no cache take part
in this feature. Publishing across a module boundary is roadmap step 5 (`spec.md` §3), so the
Inventory module and the broker appear in neither diagram below. **No authentication scheme appears either**, and not only as a source of
data: AC-10 opts every Orders endpoint out, so no scheme takes part in this feature at any point. A
service built from this skeleton adds one for its own endpoints.

**C4 Context (L1):**

```mermaid
C4Context
    title orders-write-side — System Context

    System_Ext(caller, "Calling service", "Another service or front end placing and managing orders")
    Person_Ext(operator, "Operator", "Deploys the service and runs the migration pass")

    System(service, "ModularMonolith service", "Records orders, moves them through their lifecycle and reads them back. Orders have no owner, and the example endpoints require no authenticated caller")

    SystemDb(appdb, "Application database", "PostgreSQL holding the orders schema and the platform core schema")

    Rel(caller, service, "Places, confirms, cancels and reads back orders, with no credentials of any kind", "HTTPS / JSON")
    Rel(operator, service, "Runs the migration pass before traffic", "migrate start mode")
    Rel(service, appdb, "Reads and writes orders and order lines", "EF Core / Npgsql")
```

## 4. Solution strategy

**Target surface: `backend-service`, alone.** `architecture-map.md` records no frontend foundation,
no `ux-flows.md` exists, and every actor in `spec.md` §4 is a service or an operator. The feature
introduces exactly one C4 container that runs behaviour, so §5 draws one. Written to the
frontmatter as `target_surfaces: [backend-service]` and read — never re-derived — by every stage
after this one.

**Top strategic choices (the seeds for ADRs):**

1. **Dispatch domain events from a shared-kernel `SaveChangesInterceptor`, after the commit**
   (→ [ADR-0001](./adr/0001-dispatch-domain-events-from-a-savechanges-interceptor.md)). The
   interceptor is registered once in `ModuleDataAccess.AddModuleDataAccess`, so every module
   present and every module generated later inherits dispatch without writing a line. It collects
   the events from the aggregates in the `ChangeTracker` and clears them in `SavingChangesAsync`,
   then publishes them through MediatR's existing `IPublisher` in `SavedChangesAsync` — which runs
   after the database commit. The alternative, a per-module `SaveChangesAsync` override, is more
   visible to a module author but silently loses every event in a module whose author forgets it.
   Serves quality goal 3 (recoverability) and goal 2 (exemplarity: a convention that cannot be
   forgotten teaches better than one that can).

2. **Key retry-safety on a unique caller reference, with the index as the race backstop**
   (→ [ADR-0002](./adr/0002-key-retry-safety-on-a-unique-caller-reference.md)). A unique index on
   `CallerReference` carries the guarantee; the handler reads by that key before writing, which is
   the two-round-trip shape `spec.md` §6 names. When two attempts pass the read at the same time
   the index fires, and the handler treats the unique violation exactly as it treats the
   found-on-read path: re-read, compare contents, return the same identifier or refuse. Serves
   quality goal 1.

3. **Refuse the losing transition rather than retrying it, using `xmin` as the concurrency token**
   (→ [ADR-0003](./adr/0003-refuse-the-losing-transition-with-xmin.md)). The `xmin` system column
   is the repository's stated shape for PostgreSQL and costs no column of its own; it is mapped as
   a shadow property, `Property<uint>("xmin").IsRowVersion()`, because the pinned provider no
   longer carries `UseXminAsConcurrencyToken()`. On
   `DbUpdateConcurrencyException` the handler returns `Error.Conflict` rather than re-reading and
   re-applying, because AC-06b requires the loser to be told the order changed and must be read
   again. `.claude/rules/database.md` now names this module as its worked counter-example: whether
   to retry is the use case's decision, and a state transition is the case where the winner's
   change may have made the move invalid. Serves quality goal 1.

4. **Map order lines as an owned collection the order alone can reach**
   (→ [ADR-0004](./adr/0004-map-order-lines-as-an-owned-collection.md)). `OwnsMany` into an
   `order_lines` table: no `DbSet`, no independent load path, loaded with the order automatically.
   The model itself then enforces what the convention asks for — a line cannot exist without its
   order and cannot be changed around the aggregate root. Serves quality goal 2.

5. **Carry the order's lines on `OrderPlaced` only**
   (→ [ADR-0005](./adr/0005-carry-order-lines-on-order-placed-only.md)). `OrderPlaced` carries the
   order identifier, the caller reference, the placement moment and the full line set;
   `OrderConfirmed` and `OrderCancelled` carry the identifier and the moment, because a consumer
   that saw the placement already holds the lines. This closes `spec.md` §8's second open question
   with the default it stated, and it is what lets roadmap step 8 build a stock projection without
   reading this module's tables. Serves quality goal 2 and unblocks the roadmap KPI.

**Closed by the spec's own default, not re-opened here.** `spec.md` §8's first open question — can
step 5's outbox live with a dispatch point that runs *after* the commit, when an outbox row is
normally written *inside* the transaction it describes? — is resolved by adopting the spec's stated
default: keep the dispatch point, and let step 5 carry the conflict. It is recorded as a
consequence in ADR-0001 and as a risk in §11.

**No authentication or authorization decision appears in this section**, because AC-10 removed
both from the example: every Orders endpoint carries `[AllowAnonymous]`, the module reads no caller
identity (§1 ¶2), and there is nothing left for this feature to decide. The shared `ApiController`
keeps its closed-by-default `[Authorize]`, so this is the example opting out rather than the
skeleton changing its posture. A service built from this skeleton adds authentication and ownership
together, following the guard-predicate pattern decision 3 and §5 demonstrate on the lifecycle.

**One decision was deferred at this stage and has since closed** — how the unfinished-follow-up
fact of AC-13b is recorded on an order. The §11 row records it closed on 2026-11-28: a
`FollowUpPending` boolean on the order, carrying no database default, specified in
`data-model.md`.

Each tactical decision in later sections should trace to one of these seeds. Tactical decisions
that *contradict* a strategic choice are red flags — surface them in §11.

## 5. Building block view

The module keeps the repository's standard five-project layering: `Domain` depends on nothing
swappable, `Application` holds the CQRS handlers and validators, `Infrastructure` holds persistence,
`Api` holds the controller and the module registration, and `Contracts` is the module-to-module
boundary other modules may reference. This feature introduces no divergence from that shape — it
fills it in. There are **two** structural changes outside the module, both in the shared kernel: it
gains the domain-event dispatcher (ADR-0001) in its `Infrastructure` layer, registered from the
same `ModuleDataAccess` call every module already goes through; and `IRepository<T>` gains
`GetQueryable()` / `GetTrackingQueryable()` with a shared generic `Repository<T>` behind it
(ADR-0006), so a handler composes its own query instead of the interface growing a named finder per
use case.

**How a handler reaches data.** A command that **mutates** an order loads it through
`GetTrackingQueryable()`, mutates through a named method on the aggregate, and saves through the
module's `IUnitOfWork` — tracked, because EF must see the change and because the domain-event
dispatcher of ADR-0001 finds the aggregate in the `ChangeTracker`. The check-before-execute of
ADR-0002 is **one tracking read serving both purposes**: it reads by caller reference to decide
whether an order already exists and what it holds, and a retry that owes follow-up work then
re-raises on that same aggregate. Reading it untracked and loading it again to re-raise would put
the command over the round-trip budget §6 sets, so one read does both. It costs nothing on the
happy path, where it finds nothing to track. The one query reads
through `GetQueryable()` — untracked — and projects straight into its DTO, so the SQL fetches only
the columns the response carries and no EF entity is ever serialised. That split is the module's
worked instance of CQRS at the persistence seam, and `performance.md` requires it for the read
path.

**Internal decomposition:**

```
src/Modules/Orders/
├── …Orders.Domain/
│   ├── Entities/
│   │   ├── Order.cs                  aggregate root; factory Place(), named moves
│   │   │                             Confirm()/Cancel(), guard IsValidTransition(target),
│   │   │                             lines as IReadOnlyCollection<OrderLine>
│   │   ├── OrderLine.cs              owned value: product identifier + quantity
│   │   └── OrderStatus.cs            placed | confirmed | cancelled
│   ├── Events/
│   │   ├── OrderPlaced.cs            carries the line set (ADR-0005)
│   │   ├── OrderConfirmed.cs         identifier + moment
│   │   └── OrderCancelled.cs         identifier + moment
│   └── Errors/
│       └── OrderErrors.cs            the module's error catalog (§8). Domain, not
│                                     Application: the codes name business outcomes
├── …Orders.Application/
│   ├── Commands/                     one folder per use case, named for the use case
│   │   ├── PlaceOrder/               Command, Handler, LogMessages, Validator —
│   │   │                             check-before-execute (ADR-0002)
│   │   ├── ConfirmOrder/             Command, Handler, LogMessages — guard +
│   │   │                             concurrency (ADR-0003); no validator, the
│   │   │                             identifier is the whole input
│   │   └── CancelOrder/              Command, Handler, LogMessages
│   └── Queries/
│       └── GetOrder/                 Query, Handler and the DTOs it returns —
│                                     projected read, never a validator
├── …Orders.Infrastructure/
│   └── Persistence/
│       ├── OrdersDbContext.cs        the module's IUnitOfWork
│       ├── OrderConfiguration.cs     table, unique index, OwnsMany lines (ADR-0004), xmin
│       └── Migrations/               module-owned, its own schema
├── …Orders.Api/
│   ├── Controllers/V1/
│   │   └── OrdersController.cs       [AllowAnonymous] by decision (AC-10); the base
│   │                                 controller's [Authorize] is untouched
│   └── OrdersModule.cs               [Module("Orders")]
└── …Orders.Contracts/               (unchanged; no sibling module consumes Orders yet)

src/SharedKernel/
├── …SharedKernel.Application/Persistence/
│   └── Persistence.cs                      IRepository<T> gains GetQueryable() and
│                                           GetTrackingQueryable() (ADR-0006)
└── …SharedKernel.Infrastructure/Persistence/
    ├── Repository.cs                       the shared generic implementation (ADR-0006)
    ├── DomainEventDispatchInterceptor.cs   collects on saving, publishes on saved (ADR-0001)
    └── DomainEventDispatchResult.cs        scoped accumulator of handler failures

shared/ModularMonolith.Contracts/Orders/   the public wire contract: requests and responses
```

**C4 Container (L2):**

```mermaid
C4Container
    title orders-write-side — Containers

    System_Ext(caller, "Calling service", "Places and manages orders")
    Person_Ext(operator, "Operator", "Runs the migration pass")

    Container_Boundary(service, "ModularMonolith service") {
        Container(host, "API host", "ASP.NET Core on .NET 11", "Discovers modules, routes requests, runs the migration pass in migrate mode")
        Container(orders, "Orders module", "C# library set, five projects", "Order aggregate, its lifecycle guards, commands, one query, module-owned migrations")
        Container(sk, "SharedKernel", "C# library set", "CQRS pipeline, persistence, health checks — and the domain-event dispatcher this feature adds")
    }

    ContainerDb(appdb, "Application database", "PostgreSQL", "orders schema holding orders and order_lines, plus the platform core schema")

    Rel(caller, host, "Places, confirms, cancels and reads back orders, unauthenticated by decision", "HTTPS / JSON")
    Rel(operator, host, "Runs the migration pass", "migrate start mode")
    Rel(host, orders, "Registers and routes to")
    Rel(orders, sk, "Commands through the mediator pipeline, saves through the unit of work")
    Rel(sk, orders, "Publishes raised domain events after the commit", "MediatR, in process")
    Rel(sk, appdb, "Reads and writes", "EF Core / Npgsql")
```

The dispatcher deliberately points **back into** the module: the shared kernel publishes an order's
events to whatever handlers are registered for them. In this feature the Orders module registers
none (`spec.md` §1), so that edge is exercised by the shared kernel's own tests. It is drawn because
it is the edge roadmap step 5 attaches its outbox to.

## 6. Runtime view

Eight flows are drawn here. The first two were seeded with the design — the placement path, which
carries the retry-safety decision, and the post-commit dispatch failure, which carries the
recoverability decision. The `sequences` stage added the remaining six: the validation refusals,
the lifecycle transitions, the racing transitions of AC-06b, the read, and two cross-cutting flows
for the dispatcher and the migration pass. Participants are the §5 containers; messages are
semantic, with no HTTP verbs, paths or status codes.

**Critical flow 1: placing an order, including the retry and the race**

```mermaid
sequenceDiagram
    actor Caller as Calling service
    participant Host as API host
    participant Orders as Orders module
    participant SK as SharedKernel
    participant DB as Application database

    Caller->>Host: place an order with a caller reference and its lines
    Host->>Orders: place-order command
    Orders->>SK: read by caller reference, tracked
    SK->>DB: select the order with that reference
    alt an order with that reference already exists
        DB-->>SK: the stored order
        SK-->>Orders: the stored order
        Orders->>Orders: compare the requested lines with the stored lines
        Orders-->>Host: same contents, so the identifier recorded the first time
        Note over Orders,Host: different contents means a refusal instead, naming the reused reference
    else no order with that reference
        DB-->>SK: no match
        Orders->>Orders: build the order through its factory, raising OrderPlaced
        Orders->>SK: save the unit of work
        SK->>DB: insert the order and its lines in one batch
        alt another attempt took the reference in between
            DB-->>SK: the unique index refuses the insert
            SK-->>Orders: the reference was taken while we were writing
            Orders->>SK: read that order again on a clean transaction
            SK-->>Orders: the order the other attempt stored
            alt the winner has recorded that it owes follow-up work
                Orders-->>Host: the same identifier, reported incomplete (AC-13b)
            else the winner is healthy, or has not recorded it yet
                Orders-->>Host: the same identifier, so both attempts agree
            end
            Note over Orders,Host: the winner records the fact after its handlers run, so a loser reading before that sees a healthy order
        else the insert commits
            DB-->>SK: committed
            SK->>SK: publish OrderPlaced to every registered handler
            SK-->>Orders: every handler succeeded
            Orders-->>Host: the new order identifier
        end
    end
    Host-->>Caller: the order identifier
```

**Critical flow 2: a domain-event handler fails after the commit**

```mermaid
sequenceDiagram
    actor Caller as Calling service
    participant Host as API host
    participant Orders as Orders module
    participant SK as SharedKernel
    participant DB as Application database

    Caller->>Host: place an order with a caller reference and its lines
    Host->>Orders: place-order command
    Orders->>SK: save the unit of work
    SK->>DB: insert the order and its lines
    DB-->>SK: committed
    Note over SK,DB: the order now exists and cannot be rolled back
    SK->>SK: publish OrderPlaced to every registered handler
    Note over SK: every handler runs even after one of them fails
    SK-->>Orders: the collected handler failures
    Orders->>SK: leave this order marked as owing follow-up work
    Orders->>SK: persist that the follow-up work is unfinished
    Note over Orders,DB: a targeted write carrying no concurrency token, so a rival moving the row cannot refuse it
    SK->>DB: set the unfinished-follow-up fact
    Orders-->>Host: failure, naming the order as stored but incomplete
    Host-->>Caller: failure, and the order identifier it did record

    Caller->>Host: retry the same placement
    Host->>Orders: place-order command
    Orders->>SK: read by caller reference, tracked
    SK-->>Orders: the stored order, follow-up still unfinished
    Orders->>Orders: raise OrderPlaced again for the owed work
    Orders->>SK: save the unit of work
    Note over Orders,SK: the save is what re-enters the dispatcher, there is no other way in
    SK->>SK: publish to every registered handler
    alt the owed work now succeeds
        SK-->>Orders: every handler succeeded
        Orders->>SK: clear the unfinished-follow-up mark
        alt the mark clears
            Orders-->>Host: the identifier recorded the first time
        else something moved the row first
            Orders-->>Host: a conflict — the work ran, the mark is stale (AC-13b)
        end
    else the owed work still fails
        Orders-->>Host: failure again, and the order is left for the next attempt
    end
    Host-->>Caller: the outcome of the retry
```

The second flow marks an order as owing follow-up work. **That question closed on 2026-11-28, in
favour of the optimistic variant** — the mark is a `FollowUpPending` boolean on the order, written
on the failure path and not before it, carrying no database default. §11 records the decision and
`data-model.md` specifies the column; the diagram above shows what was chosen rather than standing
neutral between candidates.

The retry's **save** is load-bearing rather than incidental. Under ADR-0001 the dispatcher is
entered only through `SaveChangesAsync`, so a retry that re-raised the event without saving would
never re-deliver it and AC-13b's "the retry attempts that work again" would quietly never happen.
The save re-enters the interceptor even when no column changed, because the interceptor collects
events from the `ChangeTracker` rather than from the modified rows — which is also why the retry
loads **tracked**.

**Critical flow 3: a placement refused before anything is stored**

```mermaid
sequenceDiagram
    actor Caller as Calling service
    participant Host as API host
    participant Orders as Orders module
    participant SK as SharedKernel
    participant DB as Application database

    Note over Caller,DB: no order exists for this caller reference yet
    Note over Caller,Host: the caller sends no credentials and none are required —<br/>every Orders endpoint opts out of the base controller's closed default (AC-10)
    Caller->>Host: place an order with a caller reference and its lines
    Host->>Orders: place-order command
    Orders->>Orders: check the request's shape and ranges in one pass
    alt the pass found anything wrong
        Note over Orders: a blank or over-long reference, a quantity outside one to ten thousand,<br/>a product identifier that is not a GUID, more than a hundred lines,<br/>or one product named on more than one line
        Orders-->>Host: one refusal carrying every failure the pass found —<br/>each wrong field, what that field must be, and any repeated product by name
    else the request's shape and ranges are sound
        Orders->>Orders: build the order through its factory
        alt the order carries no order lines
            Orders-->>Host: refusal, an order needs at least one order line
        else the factory's invariants hold
            Note over Orders: the product identifiers are carried as given and resolved against nothing
            Orders-->>Host: the placement continues as critical flow 1
        end
    end
    Host-->>Caller: the refusal, or the outcome of critical flow 1
    Note over Orders,DB: every refusal branch reaches neither the unit of work nor the database
```

**Critical flow 4: confirming or cancelling an order**

```mermaid
sequenceDiagram
    actor Caller as Calling service
    participant Host as API host
    participant Orders as Orders module
    participant SK as SharedKernel
    participant DB as Application database

    Note over Caller,DB: the calling service holds an order identifier and sends nothing else
    Caller->>Host: confirm, or cancel, the order with this identifier
    Host->>Orders: confirm-order command, or cancel-order command
    Orders->>SK: read the order by its identifier, tracked
    SK->>DB: select the order
    alt no order carries that identifier
        DB-->>SK: no match
        SK-->>Orders: no match
        Orders-->>Host: the order was not found, and nothing is written
    else the order exists
        DB-->>SK: the stored order and its version
        SK-->>Orders: the stored order
        Orders->>Orders: ask the aggregate whether the move it was sent is allowed from this state
        alt the order's own state forbids the move
            Orders-->>Host: refusal, this order's state forbids the move, and the order is left as it is
        else the move is allowed
            Orders->>Orders: apply the named move, raising OrderConfirmed or OrderCancelled
            Orders->>SK: save the unit of work
            SK->>DB: update the order's state
            Note over SK,DB: persists the order's new lifecycle state against the version it was read at
            DB-->>SK: committed
            SK->>SK: publish the raised event to every registered handler
            alt every handler succeeded
                SK-->>Orders: every handler succeeded
                Orders-->>Host: the change is recorded
            else a handler failed after the commit
                SK-->>Orders: the collected handler failures
                Note over Orders,DB: the move is stored and cannot be rolled back
                Orders-->>Host: failure, naming the move as stored but its follow-up work incomplete
            end
        end
    end
    Host-->>Caller: the outcome of the move
    Note over Caller,DB: the unfinished-follow-up mark of AC-13b is written by the placement path alone;<br/>a failed transition has no retry route — AC-06 refuses the repeated move,<br/>so the answer names the move as stored and promises nothing further
```

**Critical flow 5: two transitions racing on one order**

```mermaid
sequenceDiagram
    actor CallerA as Calling service A
    actor CallerB as Calling service B
    participant Host as API host
    participant Orders as Orders module
    participant SK as SharedKernel
    participant DB as Application database

    Note over CallerA,DB: one placed order at version N, and neither calling service knows of the other
    CallerA->>Host: confirm this order
    Host->>Orders: confirm-order command
    Orders->>SK: read the order by its identifier, tracked
    SK->>DB: select the order
    DB-->>SK: the order, at version N
    SK-->>Orders: the order, at version N
    CallerB->>Host: cancel the same order
    Host->>Orders: cancel-order command
    Orders->>SK: read the order by its identifier, tracked
    SK->>DB: select the order
    DB-->>SK: the same order, still at version N
    SK-->>Orders: the order, at version N
    Note over Orders: both guards pass, because the order is placed when each attempt asks
    Orders->>SK: the confirm attempt saves its unit of work
    SK->>DB: update the order, against version N
    Note over SK,DB: persists the order's lifecycle state and moves the version past N
    DB-->>SK: committed
    SK->>SK: publish OrderConfirmed to every registered handler
    SK-->>Orders: every handler succeeded
    Orders-->>Host: the confirmation is recorded
    Host-->>CallerA: the order is confirmed
    Orders->>SK: the cancel attempt saves its unit of work
    SK->>DB: update the order, against version N
    DB-->>SK: no row carries version N any more
    SK-->>Orders: the order changed underneath this attempt
    Orders-->>Host: the order changed underneath you and must be read again
    Host-->>CallerB: read the order again before deciding
    Note over CallerA,DB: which attempt wins is decided by whichever save reaches the database first;<br/>exactly one move took effect, and the order ends confirmed or cancelled, never both
```

**Critical flow 6: reading one order back**

```mermaid
sequenceDiagram
    actor Caller as Calling service
    participant Host as API host
    participant Orders as Orders module
    participant SK as SharedKernel
    participant DB as Application database

    Note over Caller,DB: the query takes no validator and changes nothing, however often it is called
    Caller->>Host: fetch the order with this identifier
    Host->>Orders: get-order query
    Orders->>SK: read by identifier, untracked, projected into the response shape
    SK->>DB: select only the columns the response carries
    alt no order carries that identifier
        DB-->>SK: no match
        SK-->>Orders: no match
        Orders-->>Host: the order was not found
    else the order exists
        DB-->>SK: the order's columns and its lines
        SK-->>Orders: the projected result
        Orders-->>Host: the lines as product identifiers and quantities, the caller reference,<br/>the lifecycle state, the moment the system placed the order,<br/>and whether its follow-up work is still unfinished
    end
    Host-->>Caller: the order, or the not-found answer
    Note over Orders,DB: nothing is written on either branch, and no entity is tracked
```

**Cross-cutting: domain events dispatched after the commit**

```mermaid
sequenceDiagram
    participant Module as Orders module
    participant SK as SharedKernel
    participant DB as Application database
    participant Handlers as Registered domain-event handlers

    Note over Module,Handlers: an aggregate has raised one or more domain events in this unit of work
    Module->>SK: save the unit of work
    SK->>SK: collect the raised events from the change tracker before the write
    SK->>DB: write the unit of work
    alt the unit of work commits
        DB-->>SK: committed
        Note over SK,Handlers: one pass over the events this committed unit of work raised, and no more
        SK->>Handlers: hand each event to every handler registered for it
        Handlers-->>SK: each handler reports its outcome, and a failure stops no other handler
        alt every handler succeeded
            SK-->>Module: success
        else one or more handlers failed
            SK-->>Module: the collected failures, so the action the calling service asked for reports failure
        end
    else the unit of work does not commit
        DB-->>SK: rolled back
        SK-->>Module: failure, and the collected events are handed to nobody
    end
    Note over Module,Handlers: an event a handler raises in turn waits for the next unit of work
```

**Cross-cutting: the migration pass applies the module's schema**

```mermaid
sequenceDiagram
    actor Operator
    participant Host as API host
    participant SK as SharedKernel
    participant Orders as Orders module
    participant DB as Application database

    Note over Operator,DB: a database the Orders module has never been applied to
    Operator->>Host: run the service in its migration start mode
    Host->>Host: discover the modules the host declares a dependency on
    Host->>SK: migrate the platform's own targets first
    SK->>DB: apply the core schema's pending migrations
    Note over SK,DB: persists the platform tables and their own migrations-history table
    DB-->>SK: applied
    Host->>Orders: migrate this module's targets, in the shared default order
    Orders->>DB: apply the module's own pending migrations
    Note over Orders,DB: persists the orders schema, its tables and its own migrations-history table
    DB-->>Orders: applied
    Orders-->>Host: what this module applied
    Host-->>Operator: the report of what was applied, and a non-zero exit if any target failed
    Note over Operator,DB: the operator named no module; the host decides the set and the order
```

**Flagged for `design`.** The dispatcher flow draws a participant §5 never declared — the **registered
domain-event handlers** the dispatcher publishes to. §5 draws the dispatcher edge as pointing back
into the module, and in this feature the Orders module registers none, so the handlers are the
shared kernel's own test handlers. The participant is drawn because AC-13 is about what happens to
*them*; §5 should name it, or say plainly that it is a test-only participant.

**Coverage.** Every §4 user story is realised by at least one flow: US-01 by critical flows 1
and 3, US-02 by flows 1 and 2, US-03 by flows 4 and 5, US-04 by flow 6, US-06 by flow 2 and the
dispatcher flow, and US-07 by the migration flow. **US-05 has no runtime path** — it asks that the
finished module teach the repository's conventions to the engineer reading it, which is satisfied
by what the code says and is checked by review.

Every §5 acceptance criterion is shown: AC-01, AC-04, AC-04b and AC-04c by critical flow 1; AC-13b
by flow 2; AC-02, AC-02b, AC-03, AC-10 and AC-11 by flow 3 — AC-10 as the opening note, since
after the decision there is no branch to draw; AC-05, AC-05b, AC-06 and AC-07 by
flow 4; AC-06b by flow 5; AC-08 and AC-09 by flow 6; AC-13 by the dispatcher flow; AC-14 by the
migration flow. **AC-12 is US-05's criterion and carries US-05's N/A** — it is satisfied by what a
module author reads in the finished code, and is checked by review rather than by a flow.


## 7. Deployment view

**The feature adds no deployment unit and no infrastructure.** It runs inside the one ASP.NET Core
host that already exists, in the same process, against the same PostgreSQL database. Replica count,
container image and compose topology are unchanged. The module's migrations travel with the module
and are applied by the host's existing `migrate` start mode, which already runs the platform's
`core` targets before every module's, in `ModuleBase.DefaultMigrationOrder`.

This is a deliberate target, not an accident of scope: `spec.md` §6 budgets **0 new external
dependencies**, measured as the number of probes on the readiness health check. No new probe is
added because nothing new is depended on. §2 of this document widens the same constraint to NuGet
packages.

**Monitoring:**

- **Logs** — Serilog, read from the `Serilog` configuration section. `LoggingBehavior` already
  records every request, its duration and the error codes it returned, by code and type only. The
  dispatcher of ADR-0001 adds one record per handler failure, carrying the event type and the
  handler type — never the event payload.
- **Alerts** — the signal that matters for this feature is **orders left with unfinished follow-up
  work**: a non-zero and growing count means handlers are failing after the commit, which is the
  AC-13b path. The fact is the `FollowUpPending` column on `orders.orders`, so the alert counts
  the rows where it is true. That count cannot see the one case where the flag write itself never
  ran — the process died between the commit and it — so pair it with an alert on the dispatcher's
  own handler-failure records, which exist whether or not the flag landed.
- **Tracing** — traces export over OTLP when `OTEL_EXPORTER_OTLP_ENDPOINT` is set and go to the
  console otherwise. One span per command or query — the use case — plus the database boundary.
  No order identifier, caller reference or request payload appears as a span attribute: those are
  high-cardinality and caller-supplied at once, and `security.md` forbids both. Correlation is
  through the trace id.

**Scaling thresholds.** No row-count threshold is set, for the same reason `spec.md` §6 sets no
availability percentage: this skeleton serves no traffic, so a number here would have nothing
behind it. What is fixed instead is the structural position at which one becomes necessary:

- The `orders` table carries one non-primary index — the unique index on the caller reference — so
  writes pay for exactly one index, and the retry-safety read is the only query it serves.
- `order_lines` is reached only through its order, so it needs no index of its own beyond the
  foreign key EF creates.
- There is **no listing endpoint**, so nothing in this feature scans the table. Roadmap step 8
  introduces listing, filtering and paging, and that is the point at which keyset pagination and a
  measured row-count threshold become real decisions rather than speculation.

## 8. Crosscutting concepts

The module inherits the repository's conventions unchanged except where a row below says otherwise.
Three rows introduce a convention the skeleton does not have today — the module error catalog, the
single transition guard, and the refusal log — each adopted because an existing production service
built on this same layering already works that way, and this module exists to teach the conventions
such a service uses.

| Concept | Convention | Where defined |
|---|---|---|
| Logging | Structured, through Serilog from the `Serilog` configuration section. `LoggingBehavior` records every request, its duration and the error codes returned — **codes and types only, never a description**, which can carry caller input. In addition, a handler writes one `LogWarning` before returning a business refusal, carrying **identifiers only**: the order identifier and the error code, never the caller reference or the line contents. | `AGENTS.md`; `.claude/rules/security.md`; this row |
| Authentication | **None, by decision (AC-10).** Every Orders endpoint carries `[AllowAnonymous]`, so the example is callable in a fresh checkout where the skeleton registers no scheme. The shared `ApiController` keeps `[Authorize]`, and its closed-by-default test still proves it on a controller that does not opt out — so the default a module author inherits is unchanged. `security.md` requires a deliberate human decision behind every `[AllowAnonymous]`; AC-10 is that decision. | `spec.md` AC-10; §11 |
| Authorization | **None at all.** The module reads no claim and no caller identity, and an order belongs to nobody — so anyone who can reach the service can act on any order. Deliberate — §1 ¶2, `spec.md` §1 ¶4, §3 and §6.1. **This example must not be deployed where it can be reached.** | `spec.md` §3, §6.1, AC-10 |
| Error handling | Handlers return `ErrorOr<T>`; no exceptions for expected failures. The module declares **one static `OrderErrors` catalog** — `OrderNotFound`, `StateTransitionNotAllowed`, `ReferenceAlreadyUsed`, `OrderChangedConcurrently`, `FollowUpIncomplete`, `TransitionFollowUpIncomplete`, `DuplicateProduct` — and handlers return its values rather than constructing an `Error` at the call site, so one code never gets two descriptions. `FollowUpIncomplete` is AC-13b's answer for an order that was stored while a handler failed after the commit, added when `sdd:api` found §6 flow 2's failure path had no code. `TransitionFollowUpIncomplete` is flow 4's equivalent, added at the `review` gate: it is a separate code precisely because the two carry different advice — a placement is retry-safe and says so, while AC-06 refuses a repeated transition, so that one promises no retry. `DuplicateProduct` is AC-02b's construction guard on the factory. `ApiController` maps error type to status and puts `code` in the `ProblemDetails` extensions; the module maps no status codes. | `AGENTS.md`; this row |
| ID strategy | GUID version 7 from `Guid.CreateVersion7()`, assigned in the application, never by the database. | `AGENTS.md` |
| Validation layering | Shape and range in a FluentValidation validator run by `ValidationBehavior` — reference length, quantity bounds, line count, product identifier shape, duplicate product. Business rules as guard predicates on the aggregate. Uniqueness in the database, as a unique index. A query takes no validator. | `.claude/rules/system-design.md`; ADR-0002 |
| Lifecycle guards | One predicate, `IsValidTransition(OrderStatus target)`, holding the table of permitted moves, rather than a `CanConfirm()` / `CanCancel()` pair. A new state needs no new predicate. Guards never throw; the handler asks and returns the matching `OrderErrors` value. | `.claude/rules/system-design.md`; this row |
| Concurrency | Optimistic, with `xmin` as the token. Whether to retry is the use case's decision, and this module works both answers: a **transition** returns `OrderErrors.OrderChangedConcurrently` without retrying, because the winner's change may have made the move invalid (ADR-0003), while writing the **unfinished-follow-up fact** is re-read and re-applied, bounded, because it stays true however the rival left the row. `.claude/rules/database.md` names both as its worked examples. | ADR-0003 |
| Domain events | Raised by named aggregate methods, never assigned. Dispatched by the shared-kernel interceptor after the unit of work commits, in **one pass** — an event raised by a handler is not dispatched in the same pass. Every handler runs even after one fails; failures are collected and returned, not thrown. | ADR-0001 |
| Persistence access | A command that mutates an order loads it tracked — through `GetByIdAsync` when it has the identifier, as confirm and cancel do, or through `GetTrackingQueryable()` when it must query — mutates through a named aggregate method, and saves through the module's `IUnitOfWork` — tracked, so EF sees the change and the dispatcher finds the aggregate in the `ChangeTracker`. ADR-0002's check-before-execute uses `GetTrackingQueryable()` too: one read serves both the comparison and the re-raise a retry owing follow-up work performs, which is what keeps the command inside §6's round-trip budget. `.claude/rules/performance.md` records that as its one sanctioned exception to the untracked-read rule. The query reads through `GetQueryable()` — untracked — and projects into its DTO before materialising. No EF entity is ever serialised. | ADR-0006; `.claude/rules/performance.md` |
| Observability | Serilog plus OTLP behind `OTEL_EXPORTER_OTLP_ENDPOINT`. One span per use case plus the database boundary. No identifier, caller reference or payload as a span attribute — high cardinality and caller-supplied at once. | `.claude/rules/performance.md`; `.claude/rules/security.md` |
| Health checks | Unchanged. The feature introduces no infrastructure dependency, so the readiness probe gains no check and liveness stays cheap. | `spec.md` §6 NFR |
| Feature flags | Not used. `IFeatureGatedRequest` exists and this feature gates nothing behind a flag — the module is the example, and an example behind a flag that is off by default teaches a disabled module. | `AGENTS.md` |
| Caching | None. Caching is roadmap step 8's subject, and this skeleton has no caching layer behind an abstraction yet. | `.claude/rules/performance.md` |
| Internationalisation | N/A — the only text the service emits is an error description, in English, aimed at a calling service rather than a person. | — |
| Integration events | N/A here — crossing a module boundary is roadmap step 5. The `core` outbox table exists with no writer and no dispatcher, and this feature adds neither. | `spec.md` §3 |

## 9. Architecture decisions

| # | Title | Status | Section |
|---|---|---|---|
| 0001 | Dispatch domain events from a shared-kernel SaveChanges interceptor | Accepted | §4 |
| 0002 | Key retry-safety on a unique caller reference, with the index as the race backstop | Accepted | §4 |
| 0003 | Refuse the losing transition with xmin rather than retrying it | Accepted | §4 |
| 0004 | Map order lines as an owned collection the order alone can reach | Accepted | §4 |
| 0005 | Carry the order's lines on OrderPlaced only | Accepted | §4 |
| 0006 | Expose tracked and untracked queryables from the shared repository | Accepted | §5 |

ADR files live under `docs/features/orders-write-side/adr/NNNN-<title>.md`.

## 10. Quality requirements

Every number below is quoted from `spec.md` §6 unless the line says otherwise. None is invented and
none is rounded. `spec.md` §6 divides its targets: the latency and throughput figures run on
hardware this repository does not control, so they are **published and do not fail the build**; the
round-trip counter and the two concurrency tests are deterministic and **do fail the build**.

**QG-1. Correctness under concurrency** *(quality goal 1)*

- **When:** several attempts at the same command arrive at once — identical placements carrying one
  caller reference, or a confirm and a cancel racing on one order.
- **Then:** **exactly one order per caller reference, however many attempts arrive at once**; and of
  two transitions racing on one order, **exactly 1 takes effect**, the loser being told the order
  changed and must be read again.
- **How verify:** two deterministic tests that fail the build. The first issues concurrent identical
  placements and counts the stored rows. The second confirms and cancels one order at the same time
  and asserts the loser is refused with `OrderErrors.OrderChangedConcurrently`. Both run against a
  container-backed database, because neither the unique index nor `xmin` exists in memory.

**QG-2. Exemplarity** *(quality goal 2)*

- **When:** a module author opens `src/Modules/Orders/` to learn the conventions before writing
  their own module, and when the automated build runs the module's suite.
- **Then:** **0** files under `src/` and `shared/` carry `// SAMPLE: delete this file`, down from a
  baseline of **18**; **5 of 5** conventions have a worked instance — a guard predicate reached by a
  handler, an aggregate owning a child collection, a retry-safe command, a transition safe under
  concurrency, and a domain event that reaches a handler (these three figures from `spec.md` §7 KPI); and
  the module's own tests complete in **≤ 3 minutes** (`spec.md` §6).
- **How verify:** a grep for the marker across `src/` and `shared/`, run in the build and asserted
  to return nothing; the per-module build job's reported duration; and, for each of the five
  conventions, the `spec.md` §7 discipline of deleting the rule and watching a named test go red.

**QG-3. Recoverability of post-commit work** *(quality goal 3)*

- **When:** a unit of work commits and a handler for one of the events it raised then fails — the
  one moment nothing can be rolled back, because the order already exists.
- **Then:** every other registered handler still runs, the failures are collected, the command
  reports failure while naming the order as stored but incomplete, the order carries the fact that
  its follow-up work is unfinished, and a retry attempts that work again.
- **How verify:** shared-kernel tests that register two handlers for one event, one of which throws,
  and assert that the second still ran, that the command returned failure, and that the order
  carries the unfinished-follow-up fact; then a second pass asserting the retry clears it on success
  and leaves it on failure. `spec.md` §6 sets no number here — the guarantee is behavioural, and the
  test is the specification. The **storage** of that fact was settled on 2026-11-28 — a
  `FollowUpPending` boolean on the order, §11 — and the behaviour these tests assert never was.

**QG-4. Efficiency of the command and query paths** *(serving quality goal 1 — a correctness
mechanism nobody can afford is a mechanism that gets removed)*

- **When:** the integration suite exercises placing an order and fetching one order against a
  container-backed database on the automated build's hardware.
- **Then:** **p95 ≤ 200 ms** placing an order and **p95 ≤ 100 ms** fetching one order, each over
  **20 warm-up requests then 200 measured**; **≥ 50 requests per second per instance** for placing
  an order, over **10 seconds of warm-up then 30 seconds measured** at a fixed concurrency; and
  **≤ 2** database round trips per order command.
- **How verify:** the module's integration suite publishes the three figures and a miss does not
  fail the build, because the hardware is not controlled. The round-trip count **does** fail the
  build: a test counts the commands the handler sends to the server — not the SQL statements inside
  one batch — for the check-before-execute read and the write. Inserting an order and its lines is
  **one** round trip even though EF sends two `INSERT` statements in that batch. The commit, and any
  work a handler does after it, fall outside the budget — `spec.md` §6 says so in those words — so
  any follow-up write on the failure path of QG-3 is not counted, the `FollowUpPending` write §11 settles on. A
  third round trip on the command path fails the test. §11 records that `spec.md` §6 names this aspect
  "round trips" while describing its measurement as counting statements.

**QG-5. Operability of the migration pass** *(a §1 constraint rather than a top-3 goal, measured
because it already is)*

- **When:** an operator runs the migration pass against a database the Orders module has never been
  applied to.
- **Then:** **0 failures over 1 apply-and-revert cycle** against a real server, with the platform's
  `core` tables migrated before the module's and the module's tables created in its own schema.
- **How verify:** `.template/module/verify/verify-migration.sh`, which already runs over every
  module present and asserts a history table per schema. It exists today and needs no new work.

**QG-6. Availability — no new way to be unavailable** *(a §1 constraint, listed so §10 covers every
`spec.md` §6 aspect)*

- **When:** the readiness probe is evaluated after this feature ships.
- **Then:** **0 new external dependencies** — the count of dependencies the readiness probe probes
  is unchanged. `spec.md` §6 deliberately sets no availability percentage, because the skeleton
  serves no traffic and a percentage would be a number with nothing behind it.
- **How verify:** assert the set of readiness checks registered by
  `AddInfrastructureHealthChecks` is the same before and after. §7 and the §8 "Health checks" row
  state the same target from the deployment and convention sides; it is repeated here because §10
  is the section a later stage reads for verifiable targets.

## 11. Risks and technical debt

Severity is `Low` / `Medium` / `High` for an ordinary risk, and the literal **`Open question`**
for a decision that is not yet taken — whether it was deferred during this document's walk or
carried forward from `spec.md` §8. Both kinds carry a mandatory owner and a due trigger.

| Risk / debt | Severity | Mitigation | Owner |
|---|---|---|---|
| ~~Open architectural decision: where and how the unfinished-follow-up fact of AC-13b is recorded on an order~~ **Closed 2026-11-28** | Low | **Resolved in `data-model.md`: the optimistic variant.** `orders.FollowUpPending`, a `boolean NOT NULL` carrying no database default — the aggregate's factory sets it false, so a default would be a second place to change it — written only when a handler fails after the commit and cleared when a retry's handlers succeed. The pessimistic variant was refused because clearing the flag costs a third round trip on every successful placement, and `spec.md` §6 budgets two with QG-4 failing the build over it. Residual risk, accepted: a process that dies between the commit and the flag write leaves the order looking healthy, and a later retry then reports success and re-runs nothing, so that order needs reconciling rather than retrying. The flag write itself carries no concurrency token, so a concurrent writer cannot cause this; only the process dying can | Tech Lead |
| Open architectural decision: retargeting `verify-parity.sh`, which asserts the Orders module is still the generator's output and which this feature makes false by design | Open question | Resolve before `sdd:tasks`. `spec.md` §8 states the default: point the check at the throwaway module the build already generates on every run, and record in `AGENTS.md` that Orders is no longer the parity target | Eugene Potashkin |
| The domain-event dispatcher ships with **no module consuming its own events**, so a capability nobody exercises reaches step 5 with its gaps undiscovered | Medium | Accepted knowingly in `spec.md` §1 ¶6. The shared kernel's own tests register handlers, including one that fails, so the mechanism is evidenced even though no module uses it. Step 5 is the first real consumer and is the next roadmap step, which keeps the gap short | Skeleton maintainer |
| Post-commit dispatch may not survive step 5's outbox, which normally writes its row inside the transaction it describes | Medium | `spec.md` §8 resolved this by default — keep the dispatch point, let step 5 carry the conflict. Recorded in ADR-0001's Consequences. If step 5 needs atomicity it supersedes ADR-0001 rather than amending it, and the module code barely moves because the mechanism is in the shared kernel | Tech Lead |
| **Deviation from `.claude/rules/security.md` and `AGENTS.md`:** both say the generated example endpoint is the *one* `[AllowAnonymous]` opt-out and that it is deleted with the sample. AC-10 makes every Orders endpoint an opt-out and keeps it after the sample is gone | Low | Deliberate, decided by the repository's owner and recorded as AC-10. `security.md` already requires a human decision behind every `[AllowAnonymous]`, so the rule is satisfied rather than broken — but its *wording* now describes a world with one opt-out that no longer exists. **T11 carries the wording fix to both files.** The shared `ApiController` keeps `[Authorize]`, so the closed default a real endpoint inherits is untouched, and `ClosedByDefaultTests` still proves it on its own controller | Eugene Potashkin |
| **The example ships unauthenticated, so it must not be deployed where it can be reached** | Medium | Accepted as the cost of AC-10: an example nobody can call teaches nothing, and the skeleton registers no scheme. Stated in `spec.md` §6.1 and §3, in §8 here, and in the module's own code comment. A service built from this skeleton deletes the attribute with the example and adds a scheme | Eugene Potashkin |
| ~~**Deviation from `.claude/rules/database.md`:** that file prescribes a bounded retry on `DbUpdateConcurrencyException`; this feature returns a conflict instead and does not retry~~ | Resolved 2026-11-30 | The rule was the thing that was wrong. It now says whether to retry is the use case's decision, names a bounded re-read-and-re-apply as right for a change still correct against the row as it now is, and names this module's transition as the opposite case. The two no longer disagree, and ADR-0003 records the same | Tech Lead |
| `ApiController.Problem(...)` maps **only `errors[0]`** unless every error is a validation error, so a handler returning several errors loses all but the first | Medium | Out of this feature's scope to fix. The module sidesteps it by returning one error at a time, which is what the guard-predicate pattern produces anyway. Raised here so the next feature that needs multi-error responses finds it recorded rather than discovering it | Skeleton maintainer |
| ADR-0006 returns `IQueryable` from the repository, so the aggregate boundary becomes a convention again — a handler *can* project a fragment of an order or query order lines around the root, and nothing stops it | Medium | Accepted in ADR-0006. `performance.md` and code review are the only guards today. An architecture test asserting that no handler outside the module's own infrastructure references `OrderLine` directly would close it, and is worth considering in roadmap step 6 | Tech Lead |
| EF Core reaches the Application layer through `IQueryable` and the `Microsoft.EntityFrameworkCore` using that `AnyAsync` / `FirstOrDefaultAsync` need | Low | The architecture test enforces that the **Domain** layer references neither the mediator nor the ORM, and that stays true. The Application layer was never covered by that rule. Recorded so nobody reads ADR-0006 as having weakened an enforced rule | Skeleton maintainer |
| `xmin` is PostgreSQL-specific, so a service built from this skeleton on another database silently loses the concurrency guard and the test that proves it | Low | Named in ADR-0003's Consequences. `.claude/rules/database.md` already states that the shadow-property `xmin` mapping is the PostgreSQL shape, and that `IsRowVersion()` on a real column is the SQL Server one, so the skeleton is explicitly PostgreSQL-bound on this point | Skeleton maintainer |
| `spec.md` §6 names one NFR aspect "Database **round trips** per order command" while describing its measurement as counting **statements**; with order lines in their own table those differ | Low | §10 QG-4 settles it on round trips and says so explicitly. The number **2** is unchanged. `spec.md` itself is not edited — if the spec is revised for another reason, this wording is worth correcting then | Tech Lead |
| This step touches the shared kernel, so it is **no longer parallel-safe** with roadmap step 5 or anything else changing shared code | Medium | Recorded in `spec.md` §1 ¶6 and in the roadmap row. The execution path is corrected in the same change, so no two sessions run against the shared kernel at once | Eugene Potashkin |
| The module's integration tests start a container-backed database, and the suite must stay **≤ 3 minutes** or engineers stop running it locally | Medium | The target is an NFR with a measurement already in place — the per-module build job. The concurrency tests are the expensive ones; they share one container and one Respawn reset rather than starting a database each | Eugene Potashkin |

**Accepted debt (acceptable in v1, plan to fix later):**

- **The unfinished-follow-up marker is a hand-rolled precursor to the outbox.** `spec.md` §3 names
  it as such and expects step 5 to replace it rather than build beside it. Accepted because the
  alternative is teaching a silently lost side effect.
- ~~**The empty `IOrderRepository` marker adds ceremony**~~ **Withdrawn at the `review` gate,
  2026-11-30.** The marker and `OrderRepository` were never built: `.claude/rules/csharp.md` says a
  module registers the shared `Repository<T>` directly and that a subclass adding no method is a
  type with nothing to say. ADR-0006 carries a superseding note; what it decided about the shared
  repository exposing both queryables stands.
- **No rate limit on placing orders.** `spec.md` §6.1 accepts this explicitly: a limit is a
  deployment's decision about its own callers, and a number chosen here would have no traffic
  behind it.
- **The module requires no authentication and makes no authorization decision at all.** Deliberate
  (§1 ¶2, AC-10). The first things a service built from this skeleton must add are a scheme and
  ownership, and the guard-predicate pattern this module demonstrates on the lifecycle is the shape
  that ownership rule follows.

## 12. Glossary

Domain terms are canonical in [`CONTEXT.md`](./CONTEXT.md); they are repeated here only where this
document leans on them. The technical terms below were introduced by this document's decisions and
are **not** in `CONTEXT.md` — if any of them starts appearing in conversation beyond this feature,
it belongs in the repository-wide glossary, which `/sdd:glossary` maintains.

| Term | Meaning |
|---|---|
| Order | The aggregate root this module owns. Carries at least one order line and moves through the order lifecycle. Created through a static factory, never by assigning properties. **Belongs to nobody** — the example models no owner |
| Order line | A child of the order: one product identifier and a quantity. Exposed as a read-only collection, changed only through the order, and mapped as an owned collection so the model enforces that (ADR-0004) |
| Order lifecycle | `placed` on creation, then `confirmed` or `cancelled`. Each move is a named method raising a domain event. There is no path back out of confirmed or cancelled |
| Guard predicate | `IsValidTransition(OrderStatus target)` on the order: it answers whether a move is allowed. The rule lives on the aggregate; the handler asks and returns the matching `OrderErrors` value. A guard never throws |
| Caller reference | The calling service's own reference for an order, supplied with the request and unique across all orders. It is what makes placing an order safe to retry |
| Retry-safe | A repeat carrying the same caller reference and the same contents yields the same order and reports success. A repeat carrying different contents is refused, not swallowed. One exception: when the first attempt left follow-up work unfinished, the retry finishes that work |
| Follow-up work | What the handlers of an order's domain events owe once the order is stored. It runs after the commit, in process and inside this module. **Not** an integration event — that crosses a module boundary and belongs to roadmap step 5 |
| Check-before-execute | Reading by the natural business key before writing, so the common retry costs no error. It is an optimisation, not the guarantee — the unique index is the guarantee (ADR-0002) |
| Blast radius | How painful a decision is to reverse later. The three-criteria gate — irreversible, multi-module, has legitimate alternatives — decides which decisions in this document became ADRs rather than inline notes |
| Concurrency token | A column the database compares on update to detect that someone else changed the row first. Here it is `xmin`, a PostgreSQL system column that changes on every update, so no column is added (ADR-0003) |
| Tracked / untracked query | A tracked query lets EF remember the entity so changes can be saved; an untracked one does not, and is faster and smaller. Commands load tracked, the query loads untracked and projects (ADR-0006) |
| Savepoint | A marker inside a transaction that a single failed statement can be rolled back to without aborting the whole transaction. Needed because PostgreSQL aborts the entire transaction on any error, including the unique violation of ADR-0002 |
| Round trip | One command sent to the database server and its reply. Several SQL statements EF sends in one batch cost one round trip, which is what the §10 QG-4 budget counts |
| Target surface | What this feature builds, in C4 terms: the containers it introduces. Here, `backend-service` alone — recorded in the frontmatter and read, never re-derived, by every later stage |
