# System design — CQRS, domain model, events, module boundaries

## CQRS discipline

- A command promises "state changed correctly". A query promises "nothing changed, however many times you call it".
- **Queries never mutate.** No last-accessed stamps, no lazy creation on read, no side effects. Breaking this gives you non-determinism under concurrency.
- Name a command for business intent — `PlaceOrder`, not `SaveOrder` — and give it only what the use case needs.
- Validation layering: shape and range in a FluentValidation validator, business rules on the aggregate, uniqueness and consistency in database constraints.
- A command takes a validator where its shape needs one. A query takes a validator only for the shape of its input, never for a business rule. `ListProductsQueryValidator` is the worked example: it bounds the page.
- A command handler holds its whole use case in one method: load, change, save once. It has no base class. Two handlers with the same steps repeat them.

## Domain model

- Aggregates expose `private set` properties and mutate through named methods that raise domain events. A handler never assigns a property.
- Business-rule knowledge lives on the aggregate, in the **transition method** that makes the change. The method returns `ErrorOr<Success>`: success, or the reason it refuses. A refused move changes nothing and raises nothing. The handler returns that reason as it is. `Product.Discontinue` and `Order.Confirm` are the worked examples. **Business rules never throw.**
- Never inline a rule in a handler. If the transition method does not hold the rule yet, add it there. A rule duplicated across handlers is a rule the next endpoint silently drops.
- Construction goes through a static factory, with a private parameterless constructor for EF. **The factory checks nothing**: the command's validator guards the shape before it runs. `Product.Add` and `Order.Place` are the worked examples.
- Child collections are exposed as `IReadOnlyCollection<T>`; mutation goes through the root.
- A rule spanning two aggregates of one module is a domain event. One aggregate never reaches into another.
- Identifiers are GUID version 7 from `Guid.CreateVersion7()`, assigned in the application, never by the database.

## Events

Three kinds of event exist. Each has one job.

| Kind | Who hears it | Carried by |
|---|---|---|
| Domain event | handlers in the same module | `DomainEventDispatchInterceptor`, after the save commits |
| Module event | other modules in this process | `IEventBus`, in memory |
| Integration event | other services | a broker — **not built here** |

```
handler saves ─▶ commit ─▶ domain event ─▶ domain-event handler ─▶ IEventBus ─▶ module event ─▶ other module
                           └──────── inside the request ─────────────────┘     └── outside the request ──┘
```

- **Domain events** are past tense. `DomainEventDispatchInterceptor` in the shared kernel snapshots the raised events before the save and publishes them once it has committed. Know these behaviours before you rely on it:
  - **It stops at the first handler that fails, and the request fails.** The save throws `DomainEventDispatchException`, and the host answers 500 with one fixed body. Later handlers and later events do not run.
  - **A request can report failure although its change is stored.** The commit comes first. The events are gone, and nothing delivers them again.
  - **It ignores the caller's cancellation.** The change is stored, so a caller that hangs up does not cancel the handlers.
  - **It clears each aggregate's events before publishing.** An event a handler raises in turn waits for the next save.
  - **It defers while an explicit transaction is open.** The first save outside a transaction delivers the events. If nothing saves again, they are never delivered.
- **Module events** are plain records in the publisher's `Contracts` project: primitives only, no marker interface. A handler implements `IModuleEventHandler<T>` in the `Events/` folder of its Application project, and the shared kernel registers it.
  - Publish **after** the commit, from a domain-event handler. That handler is the translation point. `PublishProductDiscontinuedHandler` is the worked example.
  - Publishing does not wait for a reaction. Each handler runs in its own scope, so it cannot fail another handler or the publisher's request.
  - A failed reaction is logged and never retried. An event still waiting when the process stops is lost.
- **Integration events** are for service-to-service messaging only. Never use one between two modules of this process.
- Event handlers must be **idempotent**. Delivery may repeat or, with an in-memory transport, be lost. Never build a money-critical flow on fire-and-forget: persist state first and treat the event as a notification.
- Keep an event small — one fact — but carry enough context that the handler need not re-query the publisher.

**Status here:** the domain-event dispatcher and the in-memory event bus **are built**, and the Catalog and Orders modules rely on both. The `core` schema has an outbox table, but the broker, the outbox dispatcher and the idempotent consumer are **not** built. Those are later roadmap steps; do not write code that assumes that machinery exists.

## Module boundaries

- A module talks to another module through a **service contract** (a synchronous call to an interface in the owner's `Contracts` project) or a **module event** (asynchronous). `IProductCatalog` and `ProductDiscontinuedModuleEvent` are the worked examples. Never reference another module's `Domain`, `Application`, `Infrastructure` or `Api`.
- `shared/ModularMonolith.Contracts` is a different thing: the **public wire contract** its HTTP callers bind to, one folder per module. A module's presentation layer uses its own folder there and no other module's.
- `Contracts` dependencies between modules form no cycle. One module of a pair depends on the other: it calls the other's service contract and handles the other's module events. The other module knows nothing about it. Orders depends on the Catalog in this way.
- A module never reads another module's tables, and there are no cross-schema foreign keys. Referential integrity between modules is the application's job.
- Structural rules are enforced by `tests/ModularMonolith.ArchitectureTests`. **When you add a convention, add its test in the same change** — a rule nothing checks is a rule that erodes.

## Resilience and consistency

- Strong consistency for command processing and aggregate state. Eventual consistency for projections, caches and event consumers in other modules or services — surface the staleness rather than pretending it is not there.
- Correct forward with a compensating command, not backward. There are no cross-module rollbacks.
- Outbound HTTP always carries a timeout and a `CancellationToken`. Retry only idempotent calls, bounded, with exponential backoff and jitter. An immediate retry hammers a service that is already struggling; without jitter the retries synchronise.
- There is no resilience library here. If an outbound dependency needs retry or circuit-breaking, add `Microsoft.Extensions.Http.Resilience` on that named client rather than hand-rolling a retry loop.
- A failing downstream should degrade the feature, not the service: catch at the boundary, return the domain error, keep the rest of the request alive.
- Health checks live in the shared kernel. A new infrastructure dependency gets one in the same change. Keep **liveness** cheap — the process is up — and put dependency probes on **readiness** only. A flapping dependency on liveness restarts healthy pods.
