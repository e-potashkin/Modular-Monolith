# System design — CQRS, domain model, events, module boundaries

## CQRS discipline

- A command promises "state changed correctly". A query promises "nothing changed, however many times you call it".
- **Queries never mutate.** No last-accessed stamps, no lazy creation on read, no side effects. Breaking this gives you non-determinism under concurrency.
- Name a command for business intent — `PlaceOrder`, not `SaveOrder` — and give it only what the use case needs.
- Validation layering: shape and range in a FluentValidation validator, business rules on the aggregate, uniqueness and consistency in database constraints.
- Validators are for commands. A query takes no validator.
- A command an external caller can retry must be **idempotent**: a natural unique business key, or check-before-execute.

## Domain model

- Aggregates expose `private set` properties and mutate through named methods that raise domain events. A handler never assigns a property.
- Business-rule knowledge lives on the aggregate as a guard predicate — `CanPlace()`, `IsOwner(userId)`. The handler calls the predicate and returns the matching error. **Business rules never throw**; handlers return `ErrorOr<T>`.
- Never inline a rule in a handler. If the predicate does not exist yet, add it to the aggregate. A rule duplicated across handlers is a rule the next endpoint silently drops.
- Construction goes through a static factory with a private parameterless constructor for EF. New construction guards belong in the factory, not in each caller.
- Child collections are exposed as `IReadOnlyCollection<T>`; mutation goes through the root.
- A rule spanning two aggregates is a domain event. One aggregate never reaches into another.
- Identifiers are GUID version 7 from `Guid.CreateVersion7()`, assigned in the application, never by the database.

## Events

- **Domain events** are in-module and past tense. The unit of work dispatches them after `SaveChanges`, with handlers in the application layer. **`DomainEventDispatchInterceptor` in the shared kernel is what does it** — a `SaveChangesInterceptor` that snapshots the raised events before the save and publishes them once it has committed. Two behaviours are worth knowing before you rely on it:
  - **It defers while an explicit transaction is open.** The hook fires when the save returns, not when an enclosing transaction commits, so dispatching there would run handlers before the commit. The events stay on the aggregates and the first save outside a transaction delivers them. Accepted failure mode: if nothing saves again, they are never delivered.
  - **It clears each aggregate's events before publishing**, so an event a handler raises in turn is left for the next pass rather than dispatched in this one. Accepted failure mode: a handler that fails has already lost its event from the aggregate, so a retry has to re-raise it — `Order.ReraisePlaced` is the worked example.
  - A handler that throws does not stop the others, and no failure propagates out of the save. The failures are collected on a scoped `IDomainEventDispatchResult`, and **the command handler must read it** and return an error if this save's handlers added to it; nothing else reports them. The accumulator is scoped rather than per save, so the absolute count cannot tell one save's failure from another's. `IUnitOfWork.SaveReportingFollowUpFailureAsync(dispatchResult, ct)` in the shared kernel commits and answers that question in one call; the Orders handlers and the generator's sample use it.
- **Integration events** cross a module boundary: primitives only, published **after** the transaction commits. Publishing before the commit lets a consumer act on state that then rolls back.
- The domain event handler is the translation point from domain event to integration event.
- Event handlers must be **idempotent**. Delivery may repeat or, with an in-memory transport, be lost. Never build a money-critical flow on fire-and-forget: persist state first and treat the event as a notification.
- Keep an event small — one fact — but carry enough context that the handler need not re-query.

**Status here:** the in-module domain-event dispatcher described above **is built** and the Orders module relies on it. The `core` schema has an outbox table, but the broker, the outbox dispatcher and the idempotent consumer are **not** built. Those are later roadmap steps; do not write code that assumes that machinery exists.

## Module boundaries

- A module talks to another module through its `Contracts` project (synchronous) or an integration event (asynchronous). Never reference another module's `Domain`, `Application`, `Infrastructure` or `Api`.
- `shared/ModularMonolith.Contracts` is a different thing: the **public wire contract** its HTTP callers bind to, one folder per module. A module's presentation layer uses its own folder there and no other module's.
- A module never reads another module's tables, and there are no cross-schema foreign keys. Referential integrity between modules is the application's job.
- Structural rules are enforced by `tests/ModularMonolith.ArchitectureTests`. **When you add a convention, add its test in the same change** — a rule nothing checks is a rule that erodes.

## Resilience and consistency

- Strong consistency for command processing and aggregate state. Eventual consistency for projections, caches and integration event consumers — surface the staleness rather than pretending it is not there.
- Correct forward with a compensating command, not backward. There are no cross-module rollbacks.
- Outbound HTTP always carries a timeout and a `CancellationToken`. Retry only idempotent calls, bounded, with exponential backoff and jitter. An immediate retry hammers a service that is already struggling; without jitter the retries synchronise.
- There is no resilience library here. If an outbound dependency needs retry or circuit-breaking, add `Microsoft.Extensions.Http.Resilience` on that named client rather than hand-rolling a retry loop.
- A failing downstream should degrade the feature, not the service: catch at the boundary, return the domain error, keep the rest of the request alive.
- Health checks live in the shared kernel. A new infrastructure dependency gets one in the same change. Keep **liveness** cheap — the process is up — and put dependency probes on **readiness** only. A flapping dependency on liveness restarts healthy pods.
