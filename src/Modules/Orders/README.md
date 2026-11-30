# Orders module

**This is the worked example, not a sample.** The generator emitted a sample here in step 3 and
every file of it was replaced. What is left is what a module you generate should look like once you
have deleted its samples — `AGENTS.md` points new authors at this module for five conventions it
otherwise only describes in prose.

The module is one directory. Its five projects and its tests all live here.

```
src/Modules/Orders/
  ModularMonolith.Modules.Orders.Domain          entities, events, the error catalog
  ModularMonolith.Modules.Orders.Application     commands, queries, handlers, validators
  ModularMonolith.Modules.Orders.Infrastructure  the DbContext, its configuration, migrations
  ModularMonolith.Modules.Orders.Api             the module class and the controllers
  ModularMonolith.Modules.Orders.Contracts       what other modules may use
  tests/                                         this module's tests
```

Within each project the folders are fixed, and the folder path is the namespace:
`Domain/{Entities,Events,Errors}`, `Application/{Commands,Queries}/<UseCase>/` with `Common/` for
what a use case shares, `Infrastructure/Persistence/`, `Api/Controllers/V<n>/`. One folder per use
case, named for the use case — so deleting a slice means deleting a folder. Detail and reasoning:
[`.claude/rules/csharp.md`](../../../.claude/rules/csharp.md).

## The five conventions worked through here

| Convention | Where |
|---|---|
| A guard predicate a handler asks, rather than a rule inlined in the handler | `Order.IsValidTransition`, called by `ConfirmOrderCommandHandler` and `CancelOrderCommandHandler` |
| An aggregate owning a child collection | `Order.Lines`, mapped with `OwnsMany` in `OrderConfiguration` |
| A retry-safe command | `PlaceOrderCommandHandler` — check before execute, with the unique caller reference as the backstop |
| A transition safe when two callers race | the `xmin` concurrency token in `OrderConfiguration`, proved by `OrderRaceTests` |
| A raised domain event reaching a handler | `DomainEventDispatchInterceptor` **in the shared kernel** — this module registers no handler for its own events, by decision, so the only place to see one arrive is there |

## Where tests live

1. A module keeps its tests inside its own `tests/` folder. Find them next to the code.
2. The host's tests and the shared kernel's tests stay in the repository's shared `tests/` folder.
3. The architecture tests also stay in the shared `tests/` folder.

Each test project in `tests/` runs on its own: `dotnet test --project <path to the test project>`.
The integration tests need Docker; without a reachable daemon they skip themselves and say so.

## Migrations

This module owns its migrations. They live in `Infrastructure/Persistence/Migrations/`, never in a
central migrations project, and the module's migration-history table lives in the module's own
schema — `orders`.

Add one with:

```bash
dotnet ef migrations add <Name> \
  --project src/Modules/Orders/ModularMonolith.Modules.Orders.Infrastructure \
  --startup-project src/Host/ModularMonolith.Host \
  --context OrdersDbContext \
  --output-dir Persistence/Migrations
```

Apply this module's migrations, and every other module's, with:

```bash
dotnet run --project src/Host/ModularMonolith.Host -- migrate
```

Migrations must be backward compatible: expand first, contract in a later release. See
[`docs/adr/0006-migration-failure-policy.md`](../../../docs/adr/0006-migration-failure-policy.md).

## Placing an order is retry-safe

Two identical placements create **one** order. `Reference` is a natural unique business key: it
carries a unique index, and `PlaceOrderCommandHandler` checks for it before inserting, with the
index as the backstop for the race between the check and the write. A repeat carrying the same
lines returns the identifier recorded the first time and reports success; a repeat carrying
*different* lines under a reference already used is refused, because a silently reused reference
would destroy orders.

One case is deliberately visible to the caller. If the order is stored and a domain-event handler
then fails, the placement reports failure, the order carries `FollowUpPending`, and the caller's
retry runs the owed work again. That is the only way a retry is not invisible, and it is there
because reporting success would lose the handler's work while the order looked healthy in every
query.

The retry works because the fact is recorded. Writing it carries no concurrency token, so a
concurrent request moving the order cannot cost it — see `.claude/rules/database.md` on asking
first whether a write needs a token. The one way it goes unrecorded is the process dying between
the commit and the write, and an order left that way reports success on the next retry and
re-runs nothing, so it needs reconciling rather than retrying. `sad.md` §11 records that
residual.

## This module's domain events

The aggregate raises `OrderPlaced`, `OrderConfirmed` and `OrderCancelled`, and the shared kernel's
`DomainEventDispatchInterceptor` publishes them **after** the unit of work commits. Two behaviours
matter before you depend on it:

- It **defers while an explicit transaction is open**, because the hook fires when the save returns
  rather than when an enclosing transaction commits. The events stay on the aggregates and the
  first save outside a transaction delivers them.
- It **clears an aggregate's events before publishing**, so an event a handler raises in turn waits
  for the next pass — and a handler that fails has already lost its event, so a retry must re-raise
  it. `Order.ReraisePlaced` is how this module does that.

A handler that throws does not stop the others and nothing propagates out of the save. The failures
land on a scoped `IDomainEventDispatchResult`, and **the command handler reads it** and returns an
error when this save's handlers added to it. Each save that can run handlers goes through
`IUnitOfWork.SaveReportingFollowUpFailureAsync`, which saves and answers that in one call: the
accumulator is scoped, so its absolute count would also show a failure another save left behind.
Nothing else reports them.

This module registers **no handler for its own events**, deliberately — a handler whose only purpose
is to be an example teaches nothing. The dispatcher is evidenced by the shared kernel's own tests.

## Where this module's contracts live

Two different contracts, two different places:

- `ModularMonolith.Modules.Orders.Contracts` — the **module-to-module** boundary. Another
  module may reference this; the boundary suite allows it.
- `shared/ModularMonolith.Contracts/Orders/` — the **public wire contract**, the request and
  response types this module's HTTP callers bind to, under `Requests/` and `Responses/`. It is the
  only project that ships as a package. Use your own folder there, never another module's.

## This module requires no authentication, and that is a decision about an example

Every endpoint carries `[AllowAnonymous]`, so anyone who can reach the service can place, confirm,
cancel or read any order. The skeleton chooses no authentication scheme, so an endpoint inheriting
the shared `ApiController`'s `[Authorize]` would be uncallable in a fresh checkout — and an example
nobody can call teaches nothing.

**The decision covers this controller and the generator's sample, and nothing else.** The closed
default is untouched and still proven by its own test. A service built from this skeleton deletes
the attribute along with the example, and adds ownership together with the scheme it chooses — the
guard-predicate pattern this module shows on the lifecycle is the pattern that ownership rule would
follow. See [`.claude/rules/security.md`](../../../.claude/rules/security.md).
