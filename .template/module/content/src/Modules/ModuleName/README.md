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
