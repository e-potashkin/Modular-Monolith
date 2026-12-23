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

`ModuleShapeTests` checks the shape a module author copies: no command handler has a base class, and
an aggregate has one factory, no public constructor and no public setter. `RetiredTermsTests`
searches the code, the template and the rule files for machinery this repository removed.

Each has a test that fails against a deliberately broken fixture, so the rule is proven to bite rather than passing vacuously. **Add a convention, add its test in the same change.** An architecture violation fails the build; it never warns, because a warning is a future violation.

## The generator's own tests

The module generator is covered by scripts under `.template/module/verify/`, not by the test suite — they generate into a scratch copy and never write to the tracked tree. Run them after changing the template, the wrapper or anything in the shared kernel the template depends on:

```bash
for s in .template/module/verify/verify*.sh; do bash "$s" || echo "FAILED: $s"; done
```

`verify-migration.sh` needs Docker. Without a reachable daemon it reports `SKIPPED` and exits 0, so a machine with no daemon does not read as a broken generator; `REQUIRE_DATABASE=1` forbids that, and the CI step that runs it sets the variable, so there a missing daemon is a failure. Only an absent daemon skips — an image that will not pull, a container that never becomes ready, or a migration that does not apply still fails loudly. The CI job regenerates a throwaway module, so a shared-kernel change that breaks the template fails the build that caused it.

**Which jobs a change runs.** `.github/scripts/classify-changes.sh` decides, and the rule is exclusion, never inclusion: every job runs unless the change provably cannot reach it, so a path the classifier has never seen runs everything. Only two kinds of change skip anything — prose (`docs/`, `.claude/`, `.groma/`, `backlog/`, root markdown) skips every build job, and a change confined to one module's `src/Modules/<M>/` skips the generator's checks, because those scripts blank every module out of their scratch copy before generating. **A feature's published contract is carved out of the prose rule**: `docs/features/*/contracts/*` builds and tests, because `ContractFidelityTests` reads `openapi.yaml` and fails when the contract publishes a string the service cannot send. Left as prose, the one job that catches that would skip the one change that causes it. **`AGENTS.md` and `.claude/rules/*` are carved out too**, because `RetiredTermsTests` and `ModuleShapeTests` read them. Anything else the build reads out of a prose path needs the same carve-out and its `expect` case. `verify-parity.sh` is never skipped either, though for a different reason: it compares a freshly generated module against the template rather than a tracked one, so it guards the generator pipeline, which is reachable from more paths than the classifier enumerates. A skipped job reports "skipped", and a skipped *required* check blocks a merge, so the one required check is the `ci-ok` gate job, which always runs and passes when every job either succeeded or was not needed. **The gate forgives one thing**: a macOS job that no hosted runner ever picked up, because GitHub cancels it in the queue and that says nothing about the change. `check-job-results.sh` reads the run's job list to tell that apart from a macOS job that started and failed, prints a warning, and fails on anything unclear. To check macOS after that warning, use "Re-run all jobs". `verify-change-classifier.sh` covers which jobs run, `verify-job-results.sh` covers the gate's decision and `verify-ci-job.sh` covers the workflow's shape.

## Determinism

- Inject `TimeProvider`. A test that calls `DateTime.UtcNow` flakes at a month boundary.
- Seed generated data when a failure needs to be reproducible.
- Never synchronise with `Task.Delay`. Await the actual signal.
