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

Migrations must be backward compatible: expand first, contract in a later release. See
`docs/adr/0006-migration-failure-policy.md`.

## The sample is not idempotent

Two identical requests create two rows. The example's reference reads like a natural business key
but carries no unique index, and nothing checks before inserting — the sample stays at its smallest
so it shows the layers rather than every rule.

A real command an external caller can retry must not copy that: give it a natural unique business
key or check before executing, add the unique index in a migration, and test it by running the
command twice and asserting one row. See `.claude/rules/system-design.md` and
`.claude/rules/testing.md`.

## The sample's domain event

The example aggregate raises a domain event when it is placed. Nothing dispatches it yet: the
shared kernel carries `IDomainEvent`, `AggregateRoot.Raise`, `DomainEventNotification` and
`IDomainEventHandler`, and no publisher. The event accumulates on the tracked aggregate and no
handler runs. Publishing it is a later roadmap step, so do not build a flow that depends on it.

## Where this module's contracts live

Two different contracts, two different places:

- `ModularMonolith.Modules.ModuleName.Contracts` — the **module-to-module** boundary. Another
  module may reference this; the boundary suite allows it.
- `shared/ModularMonolith.Contracts/ModuleName/` — the **public wire contract**, the request and
  response types this module's HTTP callers bind to, under `Requests/` and `Responses/`. It is the
  only project that ships as a package. Use your own folder there, never another module's.
