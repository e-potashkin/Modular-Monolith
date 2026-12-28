# ModuleName module

The ModuleName module is one directory. Its five projects and its tests all live here.

```
src/Modules/ModuleName/
  ModularMonolith.Modules.ModuleName.Domain          entities and domain events
  ModularMonolith.Modules.ModuleName.Application     commands, queries, handlers
  ModularMonolith.Modules.ModuleName.Infrastructure  the DbContext, migrations, repositories
  ModularMonolith.Modules.ModuleName.Api             the module class and the controllers
  ModularMonolith.Modules.ModuleName.Contracts       what other modules may use
  tests/                                             this module's tests
```


### The entity's name may not be the module's

The sample writes the entity's own type — `IRepository<EntityName>` — rather than hiding it behind
an alias, because the type's name is the one domain word a reader is looking for. That only works
while the entity's name differs from the module's: inside `ModularMonolith.Modules.Billing`, a
type also called `Billing` is shadowed by the namespace and every use of it fails to compile.

The generator refuses that pairing before it writes anything, so you cannot get a module in that
state. The entity defaults to the module name with one trailing `s` removed — `Orders` gives
`Order` — and a module whose name has no trailing `s` needs `--entity`.

## Where tests live

1. A module keeps its tests inside its own `tests/` folder. Find them next to the code.
2. The host's tests and the shared kernel's tests stay in the repository's shared `tests/` folder.
3. The architecture tests also stay in the shared `tests/` folder.

Each test project in `tests/` runs on its own: `dotnet test --project <path to the test project>`.

## Migrations

**The generator creates no migration, and that is deliberate.** It does not know the schema you
are about to design, so a migration of the sample entity would freeze a table you are going to
replace, and you would delete it before writing your own. Model your aggregate first, then create
this module's first migration:

```bash
dotnet ef migrations add InitialCreate \
  --project src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Infrastructure \
  --startup-project src/Host/ModularMonolith.Host \
  --context ModuleNameDbContext \
  --output-dir Persistence/Migrations
```

That command is also how you add every later migration — only the name changes. The migration
lands in this module's own Infrastructure project, never in a central migrations project, and the
module's migration-history table lives in the module's own schema.

Apply this module's migrations, and every other module's, with:

```bash
dotnet run --project src/Host/ModularMonolith.Host -- migrate
```

**While this module has no migration**, its integration tests build their schema from the model
instead, so they still prove the mapping. The one test that proves the history table lands in this
module's own schema skips itself and says so. Creating the first migration is what switches both
over; nothing else needs changing.

Migrations must be backward compatible: expand first, contract in a later release.

## The shape the sample shows

1. The **validator** checks the command before the handler runs: a blank or an over-long name. The
   caller reads every reason at once.
2. The **factory**, `Place`, holds the same rules and refuses a wrong aggregate. It returns
   `ErrorOr<EntityName>`, and the handler returns its errors. This guards every path that has no
   validator. The limits and the messages live in the domain, and the validator uses them.
3. The **transition method**, `Close`, makes the move or returns the reason. A handler returns that
   reason. No sample command calls it.
4. The **handler** is flat: build, add, save once. It has no base class and no catch.
5. The **unit of work** is this module's own `IUnitOfWork`, which inherits from the shared
   `IBaseUnitOfWork`. Register your own interface, never the shared one: the container keeps the
   last registration, so two modules that share one would save the same context.

The Orders and Catalog modules show the same shape with more than one command.

## The sample's domain events

The aggregate raises a domain event, and the shared kernel's `DomainEventDispatchInterceptor`
publishes it **after** the unit of work commits. Three behaviours to know before you depend on it:

- It **defers while an explicit transaction is open**. The events stay on the aggregates, and the
  first save outside a transaction delivers them.
- It **clears an aggregate's events before publishing**, so nothing delivers a failed event again.
- **The first handler that fails stops the pass** and fails the save with
  `DomainEventDispatchException`. The change stays stored.

## Where this module's contracts live

Two different contracts, two different places:

- `ModularMonolith.Modules.ModuleName.Contracts` — the **module-to-module** boundary. Another
  module may reference this; the boundary suite allows it.
- `shared/ModularMonolith.Contracts/ModuleName/` — the **public wire contract**, the request and
  response types this module's HTTP callers bind to, under `Requests/` and `Responses/`. It is the
  only project that ships as a package. Use your own folder there, never another module's.
