---
paths:
  - "tests/**"
  - "**/tests/**"
  - "**/*Tests*/**"
---

# Testing

What to test, and how to keep the tests honest.

## Tooling

- **TUnit** with `TUnit.Assertions`: `await Assert.That(x).IsEqualTo(y)`. Not xUnit, not FluentAssertions.
- **NSubstitute** for substitutes.
- **NetArchTest** for structural rules, in `tests/ModularMonolith.ArchitectureTests`.
- Integration tests use **Testcontainers**; **Respawn** resets state between them.
- A module keeps its tests inside its own folder, `src/Modules/<Module>/tests/`. The host's, the shared kernel's and the architecture tests stay in the repository's shared `tests/` folder.
- A test project inherits a `NoWarn` list for the style rules a test file legitimately breaks — fixture types next to the tests that use them, and test names that are not production member names. Production code keeps those rules.

## Test behaviour, not wiring

- Assert on outcomes: the returned `ErrorOr`, the persisted state, the event raised. A test that only checks `repository.Received(1).Add(...)` proves wiring, not behaviour — prefer it only when the call *is* the contract.
- A command handler test asserts both branches: the success path really changed state, and each error path returns the right error and changed nothing.
- Never assert on log message text. Logs are diagnostics, not contracts.

## Write side

- Unit level for handler logic and transition methods, with substituted dependencies. Test a transition method for both answers: the move, and the refusal that changes nothing and raises nothing.
- Integration level against real PostgreSQL: assert on state **re-read from the database**, not on the handler's return value alone. Mapping errors and constraint violations only surface there.
- A module event handler gets a repeat test: deliver the same event twice, assert the second delivery changes nothing.
- A domain-event handler that can fail gets a test that makes it fail: assert the request fails and the change is stored.
- A command with a round-trip budget counts its commands with `RoundTripCounter` from the shared test utilities.

## Read side

- A query must be side-effect free. If a query test changes state, that is a CQRS violation, not a test problem.
- A unit test over an in-memory sequence runs LINQ-to-Objects and can pass on a query the SQL provider cannot translate. Anything translation-sensitive needs a test against real PostgreSQL.

## Contracts

- Types under `shared/ModularMonolith.Contracts` are an external API. A shape change should break a test before it breaks a consumer.
- A module event carries primitives only. So does an integration event, which must also stay serialisable.

## Architecture tests

`ModuleBoundaryTests` enforces six rules over every module present, and `SampleMarkerTests` adds
R6 over `src/` and `shared/` as a whole:

1. **R1** Every project under `src/Modules/` is a declared dependency of the host.
2. **R2** A module's domain references neither the mediator nor the ORM.
3. **R3** No module reaches into another module's internals, though its contracts are open.
4. **R4** A module's application project does not reference the shared kernel's Infrastructure.
5. **R5** Every module source file's namespace matches its folder.
6. **R6** No file under `src/` or `shared/` still carries the generator's sample marker, and
   `.template/module/content/` still carries its own.
7. **R8** The modules' `Contracts` dependencies form no cycle. The number 7 is retired and not reused.

`ModuleOwnershipTests` checks what a module owns. Each rule is one test case per folder under
`src/Modules/`, and a folder that discovery does not see fails:

1. **R2, further** A module's domain references only the runtime, `ErrorOr` and `SharedKernel.Domain`,
   and reads no clock, file, network, console, random number or environment.
2. **R9** A module's context maps no table or view of another module, excludes a shared table from its
   migrations, and has no foreign key that leaves its schema.
3. **R10** Only a module's presentation layer uses the wire contract, and only its own folder there.
4. **R11** No SQL text of a module names another module's schema.

`ModuleShapeTests` checks the shape a module author copies: no command handler has a base class, and
an aggregate has one factory that returns `ErrorOr<T>`, no public constructor and no public setter. A value object is a sealed
class with no public constructor, no public setter and one factory that returns `ErrorOr<T>`. `ModuleDocumentTests`
checks that each module's README names only types and members that exist, in its text and in its Mermaid
drawings, and that the context map in the root
`README.md` shows exactly the dependencies between modules. `IgnoredResultTests` reads
each module's source and flags an `ErrorOr` that a statement drops without `_ =`. `RetiredTermsTests`
searches the code, the template and the rule files for machinery this repository removed.

Each has a test that fails against a deliberately broken fixture, so the rule is proven to bite rather than passing vacuously. **Add a convention, add its test in the same change.** An architecture violation fails the build; it never warns, because a warning is a future violation.

## The generator's own tests

The module generator is covered by scripts under `.template/module/verify/`, not by the test suite — they generate into a scratch copy and never write to the tracked tree. Run them after changing the template, the wrapper or anything in the shared kernel the template depends on:

```bash
for s in .template/module/verify/verify*.sh; do bash "$s" || echo "FAILED: $s"; done
```

`verify-migration.sh` needs Docker. Without a reachable daemon it reports `SKIPPED` and exits 0, so a machine with no daemon does not read as a broken generator; `REQUIRE_DATABASE=1` forbids that, and the CI step that runs it sets the variable, so there a missing daemon is a failure. Only an absent daemon skips — an image that will not pull, a container that never becomes ready, or a migration that does not apply still fails loudly. The CI job regenerates a throwaway module, so a shared-kernel change that breaks the template fails the build that caused it.

**The automated build runs every check on every change.** Four check jobs exist: `build-and-test` (build, formatting, every suite and `verify-migration.sh`), `generate-and-build` (a generated module builds and the host finds it), `verify-generator` (the other verification scripts, one after another) and `generator-windows`. `publish` and `deploy` follow them on a push to `main` only. Nothing decides which check to skip, because a rule that skips jobs needs its own checks and saves only a few minutes. A new verification script runs in the build only once `ci.yml` names it. No job covers macOS: run the generator there by hand after changing it.

## Determinism

- Inject `TimeProvider`. A test that calls `DateTime.UtcNow` flakes at a month boundary.
- Seed generated data when a failure needs to be reproducible.
- Never synchronise with `Task.Delay`. Await the actual signal.
