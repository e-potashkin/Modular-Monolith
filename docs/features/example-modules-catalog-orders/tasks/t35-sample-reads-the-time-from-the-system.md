---
id: T35
title: "Read the sample's moment from TimeProvider instead of the request"
layer: "app"
deps: []
blocks: []
acs: ["AC-18"]
files_hint: [".template/module/content/shared/ModularMonolith.Contracts/ModuleName/Requests/PlaceEntityNameRequest.cs", ".template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Application/Commands/PlaceEntityName/PlaceEntityNameCommand.cs", ".template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Application/Commands/PlaceEntityName/PlaceEntityNameCommandHandler.cs", ".template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Api/Controllers/V1/ModuleNameController.cs", ".template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Domain/Entities/EntityName.cs", ".template/module/content/src/Modules/ModuleName/tests/ModularMonolith.Modules.ModuleName.UnitTests/PlaceEntityNameTests.cs", ".template/module/content/src/Modules/ModuleName/tests/ModularMonolith.Modules.ModuleName.UnitTests/PlaceEntityNameCommandValidatorTests.cs", ".template/module/content/src/Modules/ModuleName/tests/ModularMonolith.Modules.ModuleName.ApiTests/ModuleNameControllerTests.cs", ".template/module/content/src/Modules/ModuleName/tests/ModularMonolith.Modules.ModuleName.IntegrationTests/PlaceEntityNamePersistenceTests.cs", ".template/module/content/src/Modules/ModuleName/tests/ModularMonolith.Modules.ModuleName.IntegrationTests/PlaceEntityNameEndToEndTests.cs", "src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T35 — Read the sample's moment from TimeProvider instead of the request

Follow-up to the third review of 2026-12-22: [review-2026-12-22-3.md](../_review/review-2026-12-22-3.md).

## Findings to resolve

### F33 — [stage-2] The generator's sample answers 500 to a moment with a non-UTC offset

- **Where:** `.template/module/content/shared/ModularMonolith.Contracts/ModuleName/Requests/PlaceEntityNameRequest.cs:9`, `.template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Application/Commands/PlaceEntityName/PlaceEntityNameCommandHandler.cs:21`
- **Touches:** AC-18 by intent
- **Severity:** should-fix. Confirmed at runtime by the reviewer. Older than this feature.
- **Problem:** The sample stores the caller's `placedOn` unchanged, and Npgsql writes only offset 0 to a `timestamptz` column. `2026-12-22T10:00:00+02:00` answers 500; the same moment with `Z` answers 201. The sample's tests send only `DateTimeOffset.UtcNow`. The comment "The value keeps its offset" is false in the sample's `EntityName.cs:31` and in `Order.cs:26`.
- **Fix:** Owner's choice: remove `PlacedOn` from the request and the command, and read the time from `TimeProvider` in the handler, as `PlaceOrderCommandHandler` does. The missing-moment check of T31 goes with the field; its NUL check stays. Correct both comments.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

### AC-18 (US-09) — the generated module shows the same shape

> **Given** a skeleton maintainer generating a new module
> **When** the generator finishes
> **Then** the sample it wrote builds, its handler is a flat handler with one plain save, its
> aggregate uses a factory and a transition method, and the generator's own verification scripts
> pass
>
> — `spec.md §5, AC-18, verbatim`

## Definition of Done

- [x] In a generated module, the request and the command carry no moment, the handler stores the time TimeProvider gives, and a test proves it.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
