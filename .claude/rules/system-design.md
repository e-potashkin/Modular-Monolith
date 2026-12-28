# System design — CQRS, domain model, events, module boundaries

## CQRS discipline

- A command promises "state changed correctly". A query promises "nothing changed, however many times you call it".
- **Queries never mutate.** No last-accessed stamps, no lazy creation on read, no side effects. Breaking this gives you non-determinism under concurrency.
- Name a command for business intent — `PlaceOrder`, not `SaveOrder` — and give it only what the use case needs.
- Validation layering: the domain holds every rule about a value or an aggregate, and database constraints hold uniqueness and consistency. A FluentValidation validator repeats the rules of shape and range at the edge, so a caller reads every failure at once. It takes the limits and the messages from the domain.
- A command takes a validator where its shape needs one. A query takes a validator only for the shape of its input, never for a business rule. `ListProductsQueryValidator` is the worked example: it bounds the page.
- A command handler holds its whole use case in one method: load, change, save once. It has no base class. Two handlers with the same steps repeat them.

## Domain model

- Aggregates expose `private set` properties and mutate through named methods that raise domain events. A handler never assigns a property.
- Business-rule knowledge lives on the aggregate, in the **transition method** that makes the change. The method returns `ErrorOr<Success>`: success, or the reason it refuses. A refused move changes nothing and raises nothing. The handler returns that reason as it is. `Product.Discontinue` and `Order.Confirm` are the worked examples. **Business rules never throw.**
- **A rule that needs another module's answer still lives on the aggregate.** The handler asks the service contract and passes the answer to the factory or the transition method, which decides. A transition method checks its own status first. `Order.Place` and `Order.Confirm`, with their handlers, are the worked examples. An answer given at an earlier step is out of date, so each step that depends on it asks again.
- **A move that nothing can refuse returns `void`.** `Product.Delete` is the worked example.
- **No caller drops an `ErrorOr` in silence.** It returns the errors, or writes `_ =` and a comment that says why no refusal can matter. `ProductDiscontinuedModuleEventHandler` is the worked example, and `IgnoredResultTests` checks it.
- **The domain names a state or a reason with an enum, never with the word the API uses.** The controller turns it into that word. `OrderStatus` and `RefusalReason` are the worked examples.
- Never inline a rule in a handler. If the transition method does not hold the rule yet, add it there. A rule duplicated across handlers is a rule the next endpoint silently drops.
- Construction goes through one static factory, with a private parameterless constructor for EF. **The factory refuses a wrong aggregate**: it returns `ErrorOr<T>`, with every reason in one list. An aggregate that exists is right, whichever path built it. The command's validator guards the mediator's path only. The handler returns the factory's errors as they are. `Product.Add` and `Order.Place` are the worked examples.
- **A value with a rule of its own is a value object**, in the domain's `ValueObjects/` folder. It is a sealed record with a private constructor, get-only properties and one `Create` that returns `ErrorOr<T>`. `Quantity`, `ProductName` and `Price` are the worked examples. The factory of the aggregate receives it already right, or builds it from the plain value and returns its errors. `Product.Add` builds two and returns the errors of both.
  - The range lives in the value object only. The command's validator asks `Create`, so the caller still gets every failure in one pass.
  - A command, a query result and a wire type carry the plain value. The handler or the factory builds the value object and returns its errors. This is what guards a path that has no validator, such as a module event handler.
  - Check `IsError` before you read `Value`: on an error, `ErrorOr` hands back `null` and does not throw.
  - A value object may hold others. `OrderLine` holds a `Quantity`, and an order owns its lines.
  - An error that is not the caller's mistake is `Error.Failure`, not `Error.Validation`. `OrderErrors.LinePriceNegative` is the worked example: the Catalog gives that price.
  - Do not wrap a value that has no rule. A type that checks nothing is a type to open for nothing.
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

**Status here:** the domain-event dispatcher and the in-memory event bus **are built**, and the Catalog and Orders modules rely on both. The skeleton has **no** broker, no outbox and no idempotent consumer, by decision. Do not write code that assumes that machinery exists.

## Module boundaries

- A module talks to another module through a **service contract** (a synchronous call to an interface in the owner's `Contracts` project) or a **module event** (asynchronous). `IProductAvailabilityService` and `ProductDiscontinuedModuleEvent` are the worked examples. Never reference another module's `Domain`, `Application`, `Infrastructure` or `Api`.
- `shared/ModularMonolith.Contracts` is a different thing: the **public wire contract** its HTTP callers bind to, one folder per module. A module's presentation layer uses its own folder there and no other module's.
- `Contracts` dependencies between modules form no cycle. One module of a pair depends on the other: it calls the other's service contract and handles the other's module events. The other module knows nothing about it. Orders depends on the Catalog in this way.
- A module never reads another module's tables, and there are no cross-schema foreign keys. Referential integrity between modules is the application's job.
- The context map in the root `README.md` has one row for each dependency between modules. `ModuleDocumentTests` compares it with the project files, so a new dependency arrives with its row.
- Structural rules are enforced by `tests/ModularMonolith.ArchitectureTests`. **When you add a convention, add its test in the same change** — a rule nothing checks is a rule that erodes.

## Resilience and consistency

- Strong consistency for command processing and aggregate state. Eventual consistency for projections, caches and event consumers in other modules or services — surface the staleness rather than pretending it is not there.
- Correct forward with a compensating command, not backward. There are no cross-module rollbacks.
- Outbound HTTP always carries a timeout and a `CancellationToken`. Retry only idempotent calls, bounded, with exponential backoff and jitter. An immediate retry hammers a service that is already struggling; without jitter the retries synchronise.
- There is no resilience library here. If an outbound dependency needs retry or circuit-breaking, add `Microsoft.Extensions.Http.Resilience` on that named client rather than hand-rolling a retry loop.
- A failing downstream should degrade the feature, not the service: catch at the boundary, return the domain error, keep the rest of the request alive.
- Health checks live in the shared kernel. A new infrastructure dependency gets one in the same change. Keep **liveness** cheap — the process is up — and put dependency probes on **readiness** only. A flapping dependency on liveness restarts healthy pods.
