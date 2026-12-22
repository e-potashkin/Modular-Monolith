---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead", "Security reviewer"]
updated_at: "2026-12-22"
feature_size: "L"
target_surfaces: [backend-service]
---

# Software Architecture Document — example-modules-catalog-orders

<!-- 12 Arc42 sections. Empty section → <!-- N/A: <one-line reason> -->. -->
<!-- C4 Context (L1) lives inline in §3. C4 Container (L2) lives inline in §5. -->
<!-- Numbers in §10 come VERBATIM from spec.md §6 NFR — no inventing, no rounding. -->

## 1. Introduction and goals

**Intent.** This feature replaces the one Orders example with two example modules that depend in
one direction. The Catalog owns products and knows nothing about orders. Orders owns orders and
reaches the Catalog through the Catalog's contracts only. The boundary is crossed in both forms the
skeleton supports in process: one synchronous call through a service contract when an order is
placed, and one module event when a product is discontinued. The feature also makes the example
simple to read. Every handler is a flat handler with one plain save, every aggregate is built by
one factory and changed by transition methods, and the follow-up machinery, the caller reference
and the concurrency token are deleted from the modules, the shared kernel, the generator's sample
and the rule files. The readers are the module author, who copies the two modules, and the
skeleton maintainer, who keeps the shared kernel and the generator in step with them.

**Top-3 quality goals (1-liners; full scenarios in §10):**

1. **Exemplarity.** A module author reads any command handler top to bottom and sees the whole use
   case; the placement handler is at most 60 lines and no source file mentions the follow-up
   machinery.
2. **Boundary integrity.** Orders depends on the Catalog's contracts only, the Catalog depends on
   nothing of Orders, and the contract dependencies of every module present form no cycle.
3. **Bounded cost at the boundary.** Every command of either module makes at most 2 database round
   trips before its commit, and open orders follow a discontinued product within 5 s.

**Stakeholders.**

| Role | Interest | Sign-off owner? |
|---|---|---|
| Calling service | Manages products; places, confirms, cancels and reads orders | No |
| Module author | Copies the two example modules into a new module | No |
| Skeleton maintainer | Keeps the shared kernel, the generator and the rule files consistent with the examples | No |
| Operator | Runs the migration pass for both schemas before traffic | No |
| Security reviewer | Confirms the third recorded opt-out and the untouched closed default (`spec.md` §6.1) | No |
| Tech Lead | SAD approval | Yes |

**Decision overrides.**

- Decision override: "the event bus delivers a module event after the publishing request has
  answered" (`spec.md` §1, AC-13b, §8 question 3) is built as "the publishing request does not
  wait for the reaction and cannot be failed by it". The order of the answer and the reaction is
  not guaranteed — rationale: the owner asked on 2026-12-22 for the simplest mechanism. Writing to
  the channel at once is the common shape of an in-process bus, and holding events until the
  response is sent adds shared-kernel code that teaches nothing about module boundaries
  (ADR-0002). §11 carries the row to correct the spec's wording.

## 2. Constraints

**Technical.**
- .NET 11 (`net11.0`), C# 14, ASP.NET Core controllers. Warnings are errors and StyleCop runs in
  the build.
- EF Core 11.0.0 with Npgsql.EntityFrameworkCore.PostgreSQL 11.0.0, against PostgreSQL 18
  (`postgres:18-alpine` locally and in Testcontainers).
- MediatR `[12.5.0]` and MassTransit `[8.5.12]` are pinned to exact versions (root ADR-0005).
  MediatR is used only through shared-kernel abstractions. No source file uses MassTransit.
- FluentValidation 12.2.0, ErrorOr 2.1.1. Tests: TUnit 1.87.12, Testcontainers.PostgreSql 4.17.0,
  Respawn 7.0.0, NetArchTest.Rules 1.3.2.
- One deployable. A module is five projects (`Domain`, `Application`, `Infrastructure`,
  `Contracts`, `Api`) plus `tests/`. A module's domain references neither the mediator nor the ORM.
- One PostgreSQL schema per module, one scoped `DbContext` per module, no cross-schema foreign key,
  and each module's migrations and migrations-history table in its own schema (root ADR-0004).
- A module reaches another module only through that module's `Contracts` project.

**Organisational.**
- The spec quotes no deadline and no effort budget. The repository has one owner, who decides both.
- Feature size L on the full route. The change spans two modules, the shared kernel, the generator,
  the wire contract, `AGENTS.md` and five rule files.
- The owner's decisions of 2026-12-22 in `spec.md` §1 are closed and are not re-opened here.
- The working tree already holds uncommitted Orders handler edits and the staged removal of the
  handler base class. `implement` starts from that state.

**Conventions.**
- [`AGENTS.md`](../../../AGENTS.md) is the rule set; [`.claude/rules/`](../../../.claude/rules/)
  carries the reasoning.
- **Override, by `spec.md` AC-16b and by the `design` walk.** This feature rewrites parts of
  those files, so this document contradicts their current text on purpose. The complete list:
  1. The guard predicate becomes a transition method that returns the reason (ADR-0008).
  2. The factory checks nothing (ADR-0008).
  3. The rule that a retried command must be safe to repeat is removed, with its test rule in
     `testing.md` (ADR-0006).
  4. The concurrency token is removed, in `AGENTS.md` and `database.md` (ADR-0007).
  5. The dispatcher stops at the first failing domain-event handler and fails the request; the
     dispatch result and rule R7 are removed (ADR-0004, ADR-0005).
  6. "A module talks to another module through its contracts or an integration event" becomes "a
     service contract or a module event". Integration events are for service-to-service messaging
     only. This changes `system-design.md` and rule 4 of `AGENTS.md` (ADR-0003).
  7. "A query takes no validator" becomes "a query takes a validator only for the shape of its
     input". This changes `system-design.md` and two places in `csharp.md`, a file AC-16b does not
     name (§8).
  8. The recorded opt-outs become three, in `security.md` and `AGENTS.md` (ADR-0014).
- **One stated exception, no rule change.** `database.md` keeps "migrations must be backward
  compatible". ADR-0012 replaces the Orders migrations once, because nothing is deployed.
- **One rule that stays as written.** "Event handlers must be idempotent" holds for a module-event
  handler too. The Orders reaction is safe to repeat: a second delivery finds no open order.
  §11 carries the risk that a rule file is missed.
- Unchanged conventions: `ErrorOr<T>` from every handler, GUID version 7 identifiers assigned in
  the application, C# 14 extension blocks, folder path equals namespace, one folder per use case.
- This repository carries no employer, vendor, product or internal-path names.

**Regulatory / external.**
- Data classification is internal and no personal data is stored (`spec.md` §6.1).
- A security review is required: the feature adds a second set of unauthenticated endpoints and a
  third recorded opt-out. The shared closed default (`[Authorize]` on `ApiController`) is untouched.
- The example must not be deployed where it can be reached.

## 3. Context and scope

The service is a skeleton that new services start from. It serves no production traffic. A calling
service uses its HTTP surface to manage products and to place, confirm, cancel and read orders; in
this repository the calling service is whatever the tests drive. The feature changes what is
inside the service and adds no external system.

<!-- brownfield: one module (Orders) exists; the shared kernel dispatches domain events from a SaveChanges interceptor and carries an event-bus interface with no implementation; architecture-map.md predates the first module, so the code was scanned directly on 2026-12-22 -->

**External systems (in / out):**

| Actor or system | Type | Interaction |
|---|---|---|
| Calling service | System (external) | Adds, discontinues, reads and lists products; places, confirms, cancels and reads orders. Presents no credentials |
| Operator | Person | Runs the migration pass before traffic is served |
| Module author | Person | Reads the two example modules and copies their conventions |
| Skeleton maintainer | Person | Changes the shared kernel, the generator and the rule files; runs the boundary suite and the generator's verification scripts |
| PostgreSQL 18 | System (external) | Holds the `core`, `catalog` and `orders` schemas |
| Telemetry collector | System (external) | Receives traces and logs when the export endpoint is configured. Unchanged by this feature |
| Other probed dependencies | System (external) | The broker, the cache, the document store and the blob store that the readiness probe checks. This feature does not use them and adds none |

**Trust boundary.** The line is the HTTP surface. Everything a calling service sends is checked
for shape before a handler runs. A call from Orders to the Catalog's service contract stays inside
the process and inside the trust boundary.

**C4 Context (L1):**

```mermaid
C4Context
    title example-modules-catalog-orders — System Context

    Person(operator, "Operator", "Runs the migration pass before traffic")
    Person(author, "Module author", "Reads the example modules and copies them")
    Person(maintainer, "Skeleton maintainer", "Changes the shared kernel, the generator and the rules")

    System_Ext(caller, "Calling service", "Manages products and orders, presents no credentials")
    System(app, "Modular Monolith service", "One deployable holding the Catalog and Orders example modules")
    SystemDb_Ext(pg, "PostgreSQL 18", "Schemas core, catalog and orders")
    System_Ext(telemetry, "Telemetry collector", "Receives traces and logs when configured")
    System_Ext(probed, "Other probed dependencies", "Broker, cache, document store and blob store, unused by this feature")

    Rel(caller, app, "Manages products and orders", "HTTPS, JSON")
    Rel(operator, app, "Runs the migration pass", "Command line")
    Rel(author, app, "Reads the example modules", "Source code")
    Rel(maintainer, app, "Changes and verifies the skeleton", "Source code, test suites")
    Rel(app, pg, "Reads and writes three schemas", "Npgsql")
    Rel(app, telemetry, "Exports traces and logs", "OTLP")
    Rel(app, probed, "Probes on readiness only", "Health checks")
```

## 4. Solution strategy

**Target surface: `backend-service`, alone.** Every actor in `spec.md` §4 is a service, a
developer or an operator, the repository has no frontend foundation and no `ux-flows.md` exists.
The event bus runs a background reader, but the reader lives in the same process as the HTTP host
and is not deployed on its own. The feature therefore owns one deployable unit. §5 draws it as one
process boundary that holds four logical containers.
Written to the frontmatter as `target_surfaces: [backend-service]` and read, never re-derived, by
every later stage. One surface does not cross the blast-radius gate, so it has no ADR.

**Top strategic choices (the seeds for ADRs):**

1. **Cross the boundary synchronously with one batch service contract call that returns a verdict
   per product** (→ [ADR-0001](./adr/0001-return-a-verdict-per-product-from-one-batch-service-contract-call.md)).
   The Catalog publishes the interface and the verdict type in its `Contracts` project and
   implements them. Orders asks once for all the products of an order and gets, for each, one of
   three answers: can be ordered with its price, not held, or discontinued. The Catalog owns the
   rule (AC-08) and placement stays at two round trips. Serves quality goals 2 and 3.

2. **Cross the boundary asynchronously with a module event on an in-memory channel and a hosted
   reader** (→ [ADR-0002](./adr/0002-deliver-module-events-through-an-in-memory-channel-and-a-hosted-reader.md)).
   Publishing writes to a channel. One hosted reader calls every registered handler, each
   in a new scope of its own. Nothing is stored, a failing reaction is logged and not retried, and
   the publishing request does not wait. Serves quality goals 1 and 3.

3. **Reuse the kernel's `IEventBus` for module events, as plain records, and delete the
   integration-event contract** (→ [ADR-0003](./adr/0003-reuse-the-kernel-event-bus-for-module-events.md)).
   A module event has no marker interface, so a `Contracts` project keeps zero project references.
   `IIntegrationEvent` leaves the kernel until the service-to-service step builds its own contract.
   Serves quality goal 2.

4. **Fail the request from a host exception handler when a domain-event handler fails**
   (→ [ADR-0004](./adr/0004-fail-the-request-from-a-host-exception-handler-when-a-domain-event-handler-fails.md)).
   The interceptor keeps its dispatch point after the commit. It now stops at the first failing
   handler, logs the event's type name and throws. One exception handler in the shared kernel's
   `Api` project answers every unhandled exception with a `ProblemDetails` body and no exception
   text. The status is 500, except that a `BadHttpRequestException` keeps its own 4xx status. The command handler holds no code for the case (AC-16). Serves quality goal 1.

5. **Delete the follow-up machinery from the kernel, the modules and the generator**
   (→ [ADR-0005](./adr/0005-delete-the-follow-up-machinery.md)). Boundary rule R7 goes with it.
   Serves quality goal 1.

6. **Accept duplicate placement** (→ [ADR-0006](./adr/0006-accept-duplicate-placement-without-a-caller-reference.md))
   **and accept racing moves** (→ [ADR-0007](./adr/0007-accept-racing-moves-without-a-concurrency-token.md)).
   The caller reference with its recovery and the `xmin` token with its catch are removed. Both
   costs were accepted by the owner in `spec.md` §1. Serves quality goal 1.

7. **Return the refusal reason from the transition method, and build aggregates with a factory
   that checks nothing** (→ [ADR-0008](./adr/0008-return-the-refusal-reason-from-the-transition-method.md)).
   `Product.Discontinue`, `Order.Confirm` and `Order.Cancel` either make the move and raise a
   domain event, or return the reason. The handler returns that reason unchanged. Serves quality
   goal 1.

8. **Publish the module event from a Catalog domain-event handler**
   (→ [ADR-0009](./adr/0009-publish-the-module-event-from-a-catalog-domain-event-handler.md)),
   **and cancel every open order for the product in one save**
   (→ [ADR-0010](./adr/0010-cancel-every-open-order-for-a-discontinued-product-in-one-save.md)).
   These are the two ends of the asynchronous crossing. The Catalog's end is the one worked
   instance of a domain event reaching a handler. The Orders end is all or none. Serves quality
   goals 1 and 3.

9. **Copy the price onto the order line at placement**
   (→ [ADR-0011](./adr/0011-copy-the-price-onto-the-order-line-at-placement.md)), **and replace the
   Orders migrations with one initial migration per module**
   (→ [ADR-0012](./adr/0012-replace-the-orders-migrations-with-one-initial-migration-per-module.md)).
   The order owns its copy of the price. Replacing the migrations is a stated exception to the
   backward-compatibility rule, valid only because nothing is deployed.

**Closed by the spec, not re-opened here.** Choices 5 to 9 record owner decisions of 2026-12-22
(`spec.md` §1, `clarify`). The `design` walk asked about choices 1 to 4 only, and about the target
surface.

**No concurrency strategy and no cache tier are chosen**, because the spec removes the first
(§3, ADR-0007) and closed caching as out of the example (§8, question 2). Persistence stays one
store with one schema and one `DbContext` per module (§2).

Each tactical decision in later sections should trace to one of these seeds. Tactical decisions
that *contradict* a strategic choice are red flags — surface them in §11.

## 5. Building block view

The style is the repository's own: one deployable, modules with strict boundaries, and four layers
inside each module (`Domain`, `Application`, `Infrastructure`, `Api`) plus a `Contracts` project
that is the only part another module may reference. This feature keeps that style and adds no
layer. It adds one module, reworks one, and changes three pieces of the shared kernel.

**Internal decomposition:**

```
src/Modules/Catalog/                         NEW — upstream, knows nothing about Orders
├── …Catalog.Domain/          Entities/ Product, ProductStatus · Events/ · Errors/
├── …Catalog.Application/     Commands/AddProduct · Commands/DiscontinueProduct (the command
│                             handler, and beside it the domain-event handler that publishes
│                             the module event) · Queries/GetProduct · Queries/ListProducts ·
│                             the implementation of the service contract
├── …Catalog.Infrastructure/  Persistence/ CatalogDbContext, ProductConfiguration, Migrations/
├── …Catalog.Contracts/       the service contract, its verdict type, the module event —
│                             no project reference
├── …Catalog.Api/             Controllers/V1/ · CatalogModule
└── tests/                    UnitTests · IntegrationTests · ApiTests

src/Modules/Orders/                          REWORKED — downstream
├── …Orders.Domain/           Order (factory, Confirm, Cancel), OrderLine with a price snapshot
├── …Orders.Application/      Commands/PlaceOrder, ConfirmOrder, CancelOrder · Queries/GetOrder ·
│                             the module-event handler that cancels open orders ·
│                             references Catalog.Contracts
├── …Orders.Infrastructure/   one initial migration; no caller reference, no follow-up mark,
│                             no concurrency token
└── …Orders.Contracts/        stays empty

src/SharedKernel/
├── …Application/Messaging/   IEventBus (changed) · IModuleEventHandler<T> (new) ·
│                             DomainEventDispatchException (new) · the dispatch result and the
│                             follow-up save extension (deleted) · IIntegrationEvent (deleted)
├── …Infrastructure/          Persistence/ the dispatch interceptor (stops and throws) ·
│                             Messaging/ the in-memory event bus and its hosted reader (new)
└── …Api/                     the handler for unhandled exceptions (new)

shared/ModularMonolith.Contracts/            Catalog/ (new) · Orders/ (changed)
src/Host/                                    references the Catalog's projects; registers the
                                             exception handler
tests/ModularMonolith.ArchitectureTests/     rule R7 removed · the cycle rule added (ADR-0013)
.template/module/content/                    the sample rewritten to the same shape
```

**Tactical decisions made here, inline.**

- The service contract's implementation lives in the Catalog's `Application` project and reads
  through the shared repository's untracked query. It needs no new abstraction.
- A module-event handler is registered by the shared kernel from the module assemblies, the same
  way mediator handlers are. A module writes no registration line for it.
- `DomainEventDispatchException` lives in `SharedKernel.Application`, so the interceptor in
  `Infrastructure` throws it and the exception handler in `Api` can name it.
- Both modules keep the default migration order. No cross-schema foreign key exists, so the
  Catalog's schema and the Orders schema do not depend on each other; the platform's tables still
  migrate first.
- The Catalog's wire contract goes in its own folder of `shared/ModularMonolith.Contracts`, as the
  Orders one does.

**C4 Container (L2):**

```mermaid
C4Container
    title example-modules-catalog-orders — Containers

    System_Ext(caller, "Calling service", "Manages products and orders")
    Person(operator, "Operator", "Runs the migration pass")

    Container_Boundary(app, "Modular Monolith service, one process") {
        Container(host, "Host", "ASP.NET Core, .NET 11", "HTTP surface, module discovery, migration pass, answer for unhandled exceptions")
        Container(catalog, "Catalog module", "C#, five projects", "Owns products, publishes a service contract and a module event")
        Container(orders, "Orders module", "C#, five projects", "Owns orders, calls the Catalog contract, reacts to the module event")
        Container(kernel, "Shared kernel", "C#, MediatR, EF Core", "Domain-event dispatch after commit, in-memory event bus with a hosted reader")
    }

    ContainerDb(pg, "PostgreSQL 18", "One database", "Schemas core, catalog and orders, each with its own migration history")

    Rel(caller, host, "Manages products and orders", "HTTPS, JSON")
    Rel(operator, host, "Runs the migration pass", "Command line")
    Rel(host, catalog, "Routes product requests", "In process")
    Rel(host, orders, "Routes order requests", "In process")
    Rel(orders, catalog, "Asks for a verdict per product", "Service contract, synchronous")
    Rel(catalog, kernel, "Publishes product discontinued", "Event bus")
    Rel(kernel, orders, "Delivers product discontinued", "Hosted reader, new scope")
    Rel(catalog, pg, "Reads and writes schema catalog", "Npgsql")
    Rel(orders, pg, "Reads and writes schema orders", "Npgsql")
    Rel(host, pg, "Migrates core, then each module", "Npgsql")
```

## 6. Runtime view

Two flows are seeded here, one for each way a module boundary is crossed. The participants are the
containers of §5. The `sequences` stage covers every criterion of `spec.md` §5.

**Critical flow 1: placing an order — the synchronous crossing (AC-06, AC-07, AC-08)**

```mermaid
sequenceDiagram
    actor Caller as Calling service
    participant Host
    participant Orders as Orders module
    participant Catalog as Catalog module
    participant PG as PostgreSQL 18
    Caller->>Host: place an order with products and quantities
    Host->>Orders: place order command
    alt the order has an invalid shape
        Orders-->>Host: which part is wrong and what it must be
        Host-->>Caller: refusal, nothing stored
    else the shape is valid
        Orders->>Catalog: verdict for all the products, one call
        Catalog->>PG: read the products in schema catalog
        PG-->>Catalog: the products found
        Catalog-->>Orders: one verdict per product
        alt a product is not held or is discontinued
            Orders-->>Host: every refused product with its own reason
            Host-->>Caller: refusal, nothing stored
        else every product can be ordered
            Orders->>Orders: build the order with a price snapshot on each line
            Orders->>PG: store the order and its lines in schema orders
            PG-->>Orders: committed
            Orders-->>Host: the new order identifier
            Host-->>Caller: order placed
        end
    end
```

**Critical flow 2: open orders follow a discontinued product — the asynchronous crossing
(AC-04, AC-04b, AC-04c, AC-13, AC-13b, AC-16)**

```mermaid
sequenceDiagram
    actor Caller as Calling service
    participant Host
    participant Catalog as Catalog module
    participant Kernel as Shared kernel
    participant Orders as Orders module
    participant PG as PostgreSQL 18
    Caller->>Host: discontinue a product
    Host->>Catalog: discontinue product command
    Catalog->>PG: load the product
    alt the product is not held or is already discontinued
        Catalog-->>Host: not found or already discontinued
        Host-->>Caller: refusal, nothing changed
    else the product is active
        Catalog->>PG: store the product as discontinued
        PG-->>Catalog: committed
        Catalog->>Kernel: the save dispatches the domain event after the commit
        Kernel->>Catalog: run the handler that publishes the module event
        alt the handler fails
            Kernel-->>Host: dispatch exception, the change stays stored
            Host-->>Caller: request failed, no business reason
        else the handler succeeds
            Catalog->>Kernel: publish product discontinued on the event bus
            Catalog-->>Host: done
            Host-->>Caller: product discontinued
            Note over Kernel,Orders: The hosted reader works outside the request
            Kernel->>Orders: deliver product discontinued in a new scope
            Orders->>PG: load the open orders that carry the product
            Orders->>Orders: cancel each order through its transition method
            alt the reaction fails
                Orders-->>Kernel: failure
                Kernel->>Kernel: log the failure without retry, the orders stay open
            else the reaction succeeds
                Orders->>PG: store all the cancelled orders in one save
                PG-->>Orders: committed
            end
        end
    end
```

The diagram draws the answer before the delivery. That order is the usual one and is not
guaranteed: the reader can start as soon as the event is in the channel (§1, decision override).

**Flows added by the `sequences` stage.** The two flows above stay as `design` drew them. The
seven flows below use role names only: `client`, `service`, `data-store` and `message-bus`. The
`client` is the calling service, except in the migration pass, where it is the operator. Each
note that starts with "persists" or "Reads" tells `data-model` what a flow stores and looks up.

### Add a product (US-01 — AC-01, AC-02)

```mermaid
sequenceDiagram
    autonumber
    participant C as client
    participant S as service
    participant D as data-store

    Note over C,S: Precondition: the client presents no credentials and holds a name and a price
    C->>S: add a product with a name and a price
    alt the name is blank, longer than 200 characters or carries a NUL character, or the price is missing or negative
        S-->>C: refusal naming the wrong field and what it must be
        Note over S,D: nothing is read and nothing is stored
    else the shape is valid
        S->>S: build an active product through the factory, which raises product added
        S->>D: store the product with one plain save
        Note over S,D: persists product (identifier, name, price, product status)
        D-->>S: committed
        S-->>C: the new product identifier
    end
    Note over C,D: Postcondition: one active product is stored. A name that another product carries is accepted
```

### Browse the catalog (US-03 — AC-05, AC-05b)

```mermaid
sequenceDiagram
    autonumber
    participant C as client
    participant S as service
    participant D as data-store

    Note over C,D: Precondition: the catalog holds active and discontinued products
    Note over C,D: Part 1 - read one product
    C->>S: read one product by its identifier
    S->>D: read the product by identifier
    D-->>S: the product, or nothing
    alt the catalog does not hold the product
        S-->>C: product not found
    else the catalog holds the product
        S-->>C: the product with its name, its price and its product status
    end
    Note over C,D: Part 2 - list one page
    C->>S: list products with a page number and a page size
    alt the page number is below one, or the page size is below one or above 100
        S-->>C: refusal saying what the page number or the page size must be
        Note over S,D: nothing is read
    else the shape is valid, with a page size of 20 when the client names none
        S->>D: count all the products
        D-->>S: the total
        S->>D: read one page, ordered by name and then by product identifier
        D-->>S: the products of that page, or none when the page is past the last one
        S-->>C: the page, each product with its product status, and the total
    end
    Note over S,D: persists nothing. Reads product by identifier, and products ordered by name and then identifier
```

### Confirm or cancel an order (US-05 — AC-09, AC-10, AC-11)

```mermaid
sequenceDiagram
    autonumber
    participant C as client
    participant S as service
    participant D as data-store

    Note over C,S: Precondition: the client names an order and one move, confirm or cancel
    C->>S: confirm the order, or cancel it
    S->>D: load the order by identifier
    D-->>S: the order, or nothing
    alt the module does not hold the order
        S-->>C: order not found
    else the order is already confirmed or cancelled
        S->>S: the transition method refuses and returns the reason
        S-->>C: the order cannot make that move from its current state
        Note over S,D: nothing is stored
    else the order is open
        S->>S: the transition method makes the move and raises the domain event
        S->>D: store the order with one plain save
        Note over S,D: persists order (state)
        D-->>S: committed
        S-->>C: done
    end
    Note over C,D: Postcondition: the order is confirmed or cancelled, and both are final. Two moves that race can both be stored (ADR-0007)
```

### Read an order back (US-06 — AC-12, AC-12b)

```mermaid
sequenceDiagram
    autonumber
    participant C as client
    participant S as service
    participant D as data-store

    Note over C,S: Precondition: the client names an order
    C->>S: read one order by its identifier
    S->>D: read the order and its lines by identifier
    D-->>S: the order with its lines, or nothing
    alt the module does not hold the order
        S-->>C: order not found
    else the module holds the order
        S-->>C: the state, when the order was placed, and each line with its product, quantity and price snapshot
    end
    Note over S,D: persists nothing. Reads order with its lines by identifier
```

### Open orders follow a discontinued product — the reaction (US-07 — AC-13, AC-13b)

This flow starts where critical flow 2 hands the module event to the event bus. It is the one
asynchronous flow. It has no idempotency key, no retry and no dead-letter branch on purpose
(ADR-0002, ADR-0003), and the diagram says so where each one would be.

```mermaid
sequenceDiagram
    autonumber
    participant P as service (publishing module)
    participant B as message-bus
    participant S as service (reacting module)
    participant D as data-store

    Note over P,B: Trigger: the product is stored as discontinued. The publishing request does not wait
    P->>B: publish product discontinued with the product identifier
    alt the process stops before the delivery
        Note over B,S: the event is lost. Every open order stays open and nothing repairs them later
    else the event is delivered
        B->>S: deliver product discontinued in a new scope
        Note over S: no idempotency key. A repeated delivery finds no open order and changes nothing
        S->>D: load the open orders that carry the product
        D-->>S: the open orders only. Confirmed orders and orders without the product are not loaded
        S->>S: cancel each loaded order through its transition method
        alt the reaction fails
            S-->>B: failure
            B->>B: log the event type name and the handler type name
            Note over B,S: no retry and no dead-letter. Every open order stays open
        else the reaction succeeds
            S->>D: store all the cancelled orders with one plain save
            Note over S,D: persists order (state) for every loaded order, all or none. Reads open orders by product
            D-->>S: committed
        end
    end
    Note over P,D: Postcondition: within 5 s the open orders that carry the product are cancelled. An order placed or confirmed during the reaction can be missed
```

### Cross-cutting: a domain-event handler fails after the commit (US-09 — AC-16)

Any command of either module follows this flow when its change raises a domain event that has a
handler. The worked instance is the Catalog handler that publishes the module event.

```mermaid
sequenceDiagram
    autonumber
    participant C as client
    participant S as service
    participant D as data-store

    Note over C,S: Precondition: a command whose change raises a domain event that has a handler
    C->>S: issue the command
    S->>D: store the change with one plain save
    Note over S,D: persists the aggregate that the command changed
    D-->>S: committed
    S->>S: dispatch the raised domain events, one handler after another
    alt every handler succeeds
        S-->>C: the normal answer of the command
    else a handler fails
        S->>S: stop. A handler or an event still waiting does not run
        S->>S: log the event type name and the handler type name, with no event content
        S->>S: raise the dispatch exception. The command handler holds no code for it
        S-->>C: request failed, with a fixed code and no business reason
        Note over S,D: the change stays stored and nothing delivers the event again
    end
    Note over C,D: Postcondition: the change is stored in both branches. Only the answer differs
```

### Run the migration pass (US-10 — AC-19)

```mermaid
sequenceDiagram
    autonumber
    participant C as client
    participant S as service
    participant D as data-store

    Note over C,D: Precondition: an empty database. The client is the operator at the command line
    C->>S: run the migration pass
    S->>D: prepare the platform tables in the platform schema
    Note over S,D: persists the platform tables and the platform migration history
    D-->>S: applied
    S->>D: prepare the Catalog tables in the Catalog schema
    Note over S,D: persists the Catalog tables and the Catalog migration history, both in the Catalog schema
    D-->>S: applied
    S->>D: prepare the Orders tables in the Orders schema
    Note over S,D: persists the Orders tables and the Orders migration history, both in the Orders schema
    D-->>S: applied
    S-->>C: finished without error
    Note over C,D: Postcondition: three schemas, each with its own migration history. No traffic was served
```

A failing target follows the existing failure policy (root ADR-0006), which this feature does not
change. Reverting is not an operator step: a migration test checks it (QS-7).

### Coverage of `spec.md` §4 and §5

| User story | Flow |
|---|---|
| US-01 | Add a product |
| US-02 | Critical flow 2 |
| US-03 | Browse the catalog |
| US-04 | Critical flow 1 |
| US-05 | Confirm or cancel an order |
| US-06 | Read an order back |
| US-07 | Critical flow 2, and the reaction |
| US-08 | Every command flow shows the shape: one handler, one plain save, a factory or a transition method |
| US-09 | Cross-cutting: a domain-event handler fails after the commit, and the reaction (the event bus) |
| US-10 | Run the migration pass |

| Criterion | Where it is shown |
|---|---|
| AC-01 | Add a product, the valid branch |
| AC-02 | Add a product, the refusal branch |
| AC-04, AC-04b, AC-04c | Critical flow 2, the active branch and the refusal branch |
| AC-05 | Browse the catalog, both parts |
| AC-05b | Browse the catalog, the not-found branch and the refusal branch |
| AC-06, AC-07, AC-08 | Critical flow 1 |
| AC-09 | Confirm or cancel an order, the open branch |
| AC-10 | Confirm or cancel an order, the refusal branch |
| AC-11 | Confirm or cancel an order, the not-found branch |
| AC-12, AC-12b | Read an order back |
| AC-13 | Critical flow 2, and the reaction, the success branch |
| AC-13b | The reaction, the lost-event branch and the failure branch |
| AC-14 | No flow. An attribute on the controller decides access before any flow starts. Every flow above states that the client presents no credentials or needs none |
| AC-15 | No flow. It is a statement about the source code, checked in `review` |
| AC-16 | Cross-cutting: a domain-event handler fails after the commit. Critical flow 2 shows the worked instance |
| AC-16b | No flow. A search test in the architecture suite checks it (QG-1) |
| AC-17 | No flow. The boundary suite checks it when the tests run (QG-2) |
| AC-18 | No flow. The generator and its verification scripts check it outside the service |
| AC-19 | Run the migration pass. The revert half is a migration test (QS-7) |

**Flagged by `sequences`, not decided here.**

- The reaction is asynchronous and has no idempotency key, no retry and no dead-letter branch.
  ADR-0002 and ADR-0003 already accept this, so no new ADR is needed.
- The flows need no participant that §5 does not declare. The `message-bus` is the in-memory event
  bus inside the shared kernel.
- Lookups for `data-model` to index: open orders by product (the reaction), and products ordered
  by name and then by product identifier (the list).

## 7. Deployment view

The deployment unit does not change: one image, one process, one PostgreSQL database. The hosted
reader of the event bus starts and stops with that process. The migration pass stays a start mode
of the host and now prepares three schemas in order: `core`, then `catalog` and `orders`, each
with its own migration history (AC-19). The feature adds no external dependency, so the readiness
probe's dependency count is unchanged (`spec.md` §6).

The event bus is local to a process. If a deployment runs several replicas, each replica delivers
the module events it published itself, and no replica coordinates with another. An event still in
a replica's channel when that replica stops is lost (`spec.md` §3).

**Monitoring:**
- Logs — one error entry when a domain-event handler fails (the event's type name and the
  handler's type name), and one when a reaction to a module event fails (the same two names). No
  entry carries the event's content. The exception handler logs every unhandled exception in
  full, which is where a missing authentication scheme is named. A request the server refuses to
  read is the one exception: it logs one information entry with the status, and no error.
- Traces — unchanged: exported over OTLP when the export endpoint is set. A reaction runs outside
  the request, so it starts its own trace.
- Metrics and alerts — none are added. The skeleton serves no production traffic, and the spec
  sets no alert.

**Scaling thresholds:**
- The product list is measured at 10,000 products. A catalog much larger than that should read by
  the last product seen (ADR-0015).
- A reaction loads every open order that carries the product in one read, with no bound (ADR-0010).
- One reader delivers module events one after another. A slow reaction delays the events behind
  it (ADR-0002).

## 8. Crosscutting concepts

| Concept | Convention | Where defined |
|---|---|---|
| Logging | Structured, through Serilog. Identifiers, counts, error codes and type names only; never an error description, an event's content or a request payload. New entries: a failed domain-event handler and a failed reaction, each with the event's type name and the handler's type name | `AGENTS.md` (Observability), `.claude/rules/security.md`; ADR-0002, ADR-0004 |
| Authentication | None is chosen. `ApiController` stays closed by default. Three recorded opt-outs carry `[AllowAnonymous]`: the Catalog example, the Orders example and the generator's sample | `.claude/rules/security.md`; ADR-0014 |
| Authorization | None. Neither module reads a caller identity, and an order belongs to nobody | `spec.md` §6.1 |
| Error handling | Handlers return `ErrorOr<T>`; `ApiController` maps the error type to a status code and puts `code` in `ProblemDetails`. Business rules never throw. New: any unhandled exception, including a failed domain-event dispatch, is answered by one handler with status 500, a fixed code and no exception text. That handler logs the exception in full on the server. One exception: a `BadHttpRequestException`, such as a body over the size limit, keeps its own 4xx status with the same fixed text and code, and logs one information entry | `AGENTS.md` (Errors); ADR-0004 |
| Validation | Shape and range in a FluentValidation validator; business rules in a transition method; the factory checks nothing. **Changed here:** the list query takes a validator for its page number and page size. The rule becomes "a query takes a validator only for the shape of its input, never for a business rule" (chosen in the `design` walk on 2026-12-22; kept inline because it is reversible in one change) | `.claude/rules/system-design.md` and `.claude/rules/csharp.md` (both rewritten); ADR-0008 |
| ID strategy | GUID version 7 from `Guid.CreateVersion7()`, assigned in the application | `AGENTS.md` (IDs) |
| Module-to-module calls | A service contract for a synchronous call, a module event for a reaction. Never another module's `Domain`, `Application`, `Infrastructure` or `Api`. Contract dependencies form no cycle | ADR-0001, ADR-0003, ADR-0013 |
| Events | Domain events stay in the module and are dispatched after the commit; the first failing handler stops the rest and fails the request. Module events are delivered at most once, outside the request, and a failed reaction is logged and not retried. Integration events are for service-to-service messaging and are not built | ADR-0002, ADR-0004, ADR-0009 |
| Persistence | One schema and one scoped `DbContext` per module; no cross-schema foreign key; each handler stores its change with one plain save; no concurrency token | `AGENTS.md` (rules 1 to 6); ADR-0007, ADR-0012 |
| Pagination | Page number and page size, 20 by default and 100 at most, with the total; ordered by name and then by product identifier | ADR-0015 |
| Internationalisation | N/A. Error texts are in English only | — |
| Observability | Unchanged. Traces and logs are exported over OTLP when the endpoint is set. No user identifier and no payload in a span attribute | `AGENTS.md` (Observability) |
| Rate limiting | None. A rate limit is a deployment's decision about its own callers | `spec.md` §6.1 |

## 9. Architecture decisions

| # | Title | Status | Section |
|---|---|---|---|
| 0001 | Return a verdict per product from one batch service contract call | Accepted | §4 |
| 0002 | Deliver module events through an in-memory channel and a hosted reader | Accepted | §4 |
| 0003 | Reuse the kernel event bus for module events and delete the integration-event contract | Accepted | §4 |
| 0004 | Fail the request from a host exception handler when a domain-event handler fails | Accepted | §4 |
| 0005 | Delete the follow-up machinery from the kernel, the modules and the generator | Accepted | §4 |
| 0006 | Accept duplicate placement instead of keying placement on a caller reference | Accepted | §4 |
| 0007 | Accept racing moves on one order instead of carrying a concurrency token | Accepted | §4 |
| 0008 | Return the refusal reason from the transition method and build aggregates with a factory that checks nothing | Accepted | §4 |
| 0009 | Publish the module event from a Catalog domain-event handler | Accepted | §4 |
| 0010 | Cancel every open order for a discontinued product in one save | Accepted | §4 |
| 0011 | Copy the price onto the order line at placement | Accepted | §4 |
| 0012 | Replace the Orders migrations with one initial migration per module | Accepted | §4 |
| 0013 | Forbid cycles among module contract dependencies with a full graph check | Accepted | §5 |
| 0014 | Open every Catalog endpoint to unauthenticated callers as the third recorded opt-out | Accepted | §8 |
| 0015 | Page the product list by page number with a total | Accepted | §8 |

ADR files live under `docs/features/example-modules-catalog-orders/adr/NNNN-<title>.md`.

Three of them supersede decisions of `orders-write-side`: ADR-0004 supersedes the failure-recording
half of that feature's ADR-0001, ADR-0006 supersedes its ADR-0002, and ADR-0007 supersedes its
ADR-0003.

## 10. Quality requirements

Each top-3 goal from §1 expanded into a full scenario. Every number comes from `spec.md` §6 or §7.

**QG-1. Exemplarity**
- **When:** a module author opens the placement handler, and a skeleton maintainer searches the
  modules, the shared kernel, the generator's sample and the rule files after this feature merges.
- **Then:** the placement handler is ≤ 60 lines (baseline: 197 lines). Source files that mention
  the follow-up machinery or the concurrency failure: 0 under `src/`, `shared/` and `.template/`,
  tests excluded (baseline: 19 files). Conventions with a worked instance: 6 of 6 of the new list.
- **How verify:** a test in the architecture suite that scans those trees and the six rule files
  named in AC-16b for the retired terms and fails on a match; a line count of the placement
  handler in `review`; the conventions table in `AGENTS.md` checked row by row in `review`.

**QG-2. Boundary integrity**
- **When:** the boundary suite runs over the two example modules and over every module present.
- **Then:** 0 references from the Catalog to Orders; 0 references from Orders to the Catalog
  outside its contracts; 0 cycles among the contract dependencies of every module present.
- **How verify:** the boundary suite, with a deliberately broken fixture for each direction and one
  for two modules that reference each other's contracts. ADR-0013 adds one fixture the spec does
  not list: three modules whose contract references form a ring.

**QG-3. Bounded cost at the boundary**
- **When:** any command of either module runs, and when a product carried by open orders is
  discontinued.
- **Then:** database round trips per command ≤ 2 for every command of either module, counted
  before its commit; for placement, one read through the Catalog's service contract and one
  write; the test fails on a third round trip. Time for open orders to follow a discontinued
  product ≤ 5 s.
- **How verify:** a test counting the round trips one command makes before its commit, as the
  existing counter does; an integration test that discontinues a product and waits for the open
  order to be cancelled.

**Further scenarios from `spec.md` §6.**

**QS-4. Latency (published; a miss does not fail the build)**
- **When:** the host's test suite runs against a container-backed database, 20 warm-up requests
  and then 200 measured.
- **Then:** p95 for placing an order ≤ 200 ms; p95 for reading one order or one product ≤ 100 ms;
  p95 for listing one page of 50 products from 10,000 ≤ 150 ms.
- **How verify:** `tests/ModularMonolith.Host.Tests/ExampleModulesPerformanceTests.cs` publishes the
  figures; a person reads them.

**QS-5. Largest page**
- **When:** a calling service asks for a page of 101 products.
- **Then:** the request is refused; the largest page a caller may ask for is 100 products.
- **How verify:** a test asking for 101 and asserting the refusal.

**QS-6. Availability**
- **When:** the readiness probe runs after this feature.
- **Then:** 0 new external dependencies; the probe's dependency count is unchanged.
- **How verify:** the existing readiness test's dependency count.

**QS-7. Migration reversibility**
- **When:** each module's tracked migrations are applied and reverted against a real server.
- **Then:** 0 failures over 1 apply-and-revert cycle.
- **How verify:** each module's own migration test in its integration suite;
  `.template/module/verify/verify-migration.sh` keeps covering generated modules.

**QS-8. Test suite duration (reviewed; does not fail the build)**
- **When:** the automated build's single test job prints the per-suite durations.
- **Then:** ≤ 3 minutes for each module's own tests.
- **How verify:** a person reviews the figure.

## 11. Risks and technical debt

| Risk / debt | Severity | Mitigation | Owner |
|---|---|---|---|
| A rule file or `AGENTS.md` keeps a statement this feature retires, so what a module author reads contradicts what they copy. The edit list is the eight points of §2 and spans seven files: the six that AC-16b names and `csharp.md` | Medium | The search test of QG-1 fails the build on a retired term; `review` checks the eight override points of §2 one by one, because the search test finds retired terms and not rewritten sentences | Skeleton maintainer |
| The new handler for unhandled exceptions changes the answer of every unexpected failure, and a mistake in it could put exception text in a response | Medium | A test asserts the answer carries the fixed code and no exception message; the security review of `spec.md` §6.1 reads it | Security reviewer |
| The change is wide and must land together: the shared kernel, both modules, the template, its verification scripts and the automated build. A generated module must stay equal to the template (`verify-parity.sh`) | Medium | `tasks` orders the work kernel first, then modules, then the template; the generator's verification scripts run before merge (AC-18) | Skeleton maintainer |
| With no authentication scheme, a closed endpoint raises an exception that names what is missing (`security.md`). The new exception handler answers it with the fixed 500 body, so the name is in the log only, and a test that expects the exception to escape must change | Low | The handler logs the exception in full; `tasks` updates the closed-default test to assert the 500 answer and the log entry. The closed default itself is untouched | Security reviewer |
| `spec.md` said the event bus delivers "after the publishing request has answered"; the build guarantees only that the request does not wait (§1, decision override) | Low | Corrected in `spec.md` §1, AC-13b and §8 during `implement`; tests assert both outcomes within 5 s and no order between them | Eugene Potashkin |
| A request can report failure although its change is stored (ADR-0004). A calling service that retries then discontinues an already discontinued product, or places a second order (ADR-0006) | Medium | Accepted by the owner (`spec.md` §1). The module READMEs and `system-design.md` state it | Eugene Potashkin |
| The reaction loads every open order for a product in one read, with no bound (ADR-0010) | Low | `data-model` decides the index for the read; the example is measured at small volumes; the README names the bound | Skeleton maintainer |
| The reaction can finish before the calling service reads its response, so a test that expects a strict order is flaky (ADR-0002) | Low | Tests poll for the cancelled order within the 5 s target and assert no order | Skeleton maintainer |
| A module event is a plain record with no identifier (ADR-0003). A later broker delivers at least once, and handlers written for this bus do not expect a repeat | Low | The service-to-service step defines its own integration-event contract and does not reuse `IEventBus` | Eugene Potashkin |
| The domain event and the module event for a discontinued product share one plain name, which is ambiguous in the handler that maps one to the other (ADR-0009) | Low | `tasks` fixes the two type names before any code is written | Skeleton maintainer |
| `spec.md` §7 counts 19 source files that mention the retired machinery. The scan of 2026-12-22 found 23 with a wider term list that includes migrations and READMEs | Low | `plan-tests` fixes the term list of the search test; the target stays 0 either way | Skeleton maintainer |
| The working tree holds uncommitted Orders handler edits and a staged deletion that predate this feature's tasks | Low | Commit or discard them before `implement` starts, so task diffs stay readable | Eugene Potashkin |
| `docs/architecture-map.md` predates the first module and no longer describes the code | Low | Run `/sdd:survey` after this feature merges | Skeleton maintainer |
| The spec quotes no deadline and no effort budget (§2) | Low | The owner sets both when `tasks` produces the breakdown | Eugene Potashkin |

**Accepted debt (acceptable for an example; a real service must not copy it):**
- A module event not yet delivered when the process stops is lost, and a reaction that fails is
  not retried. Open orders then stay open, and nothing sweeps afterwards (`spec.md` §1, AC-13b).
- Two moves that race on one order can both be stored, and the reaction can race a confirmation
  or a placement (ADR-0007, ADR-0010).
- Placing the same order twice creates two orders (ADR-0006).
- Every endpoint of both example modules is open to an unauthenticated caller, and discontinuing a
  product cancels open orders (ADR-0014). The example must not be deployed where it can be reached.
- The `outbox_messages` table in the `core` schema and the pinned messaging library stay unused
  until the service-to-service step. The library's version 8 loses support on 2026-12-31.
- The latency figures and the suite duration are published and do not fail the build.
- The Orders migration history is replaced, which is correct only while nothing is deployed
  (ADR-0012).

## 12. Glossary

Terms from [`CONTEXT.md`](./CONTEXT.md) that this document uses. `CONTEXT.md` is canonical.

| Term | Meaning |
|---|---|
| Calling service | The caller that manages products and places, confirms, cancels and reads orders over the HTTP surface |
| Module author | A developer adding a module to a service built from this skeleton |
| Skeleton maintainer | A developer changing the shared kernel, the host, the generator or the rule files |
| Operator | Whoever deploys the service and runs the migration pass before traffic |
| Catalog | The upstream example module. It owns products and knows nothing about orders. NOT *Inventory* |
| Orders | The downstream example module. It owns orders and depends on the Catalog through its contracts only |
| Product status | Active on creation, then discontinued. Discontinued is final |
| Order lifecycle | Placed on creation, then confirmed or cancelled. Both are final |
| Open order | An order still in the placed state |
| Price snapshot | The product's price copied onto an order line when the order is placed. NOT the product's *current price* |
| Factory | The one static method that builds an aggregate and raises its created event. It checks nothing |
| Transition method | A method on an aggregate that either makes a move and raises a domain event, or refuses it and returns the reason |
| Domain event | A fact raised by an aggregate and handled inside the module that raised it |
| Service contract | An interface a module publishes in its contracts for other modules to call in process, synchronously |
| Module event | A small fact a module publishes in its contracts for other modules to react to, in process, after its change is stored. NOT an *integration event* |
| Event bus | The shared-kernel piece that carries a module event from its publisher to its handlers inside one process. It stores nothing |
| Flat handler | A command or query handler that implements its contract directly, with no handler base class |
| Follow-up machinery | Everything `orders-write-side` built so a command could report a domain-event handler that failed after the commit. This feature deletes it |

**Terms this document introduces.** They are not in `CONTEXT.md` yet; run `/sdd:glossary` for each
before they drift.

| Term | Meaning |
|---|---|
| Verdict | The Catalog's answer about one product at placement: can be ordered with its price, not held, or discontinued (ADR-0001) |
| Reaction | The work a module does when it handles a module event; here, Orders cancelling its open orders for a discontinued product |
| Hosted reader | The background part of the event bus that takes module events from the channel and calls their handlers (ADR-0002) |
