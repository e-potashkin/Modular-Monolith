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

- Unit level for handler logic and guard predicates, with substituted dependencies.
- Integration level against real PostgreSQL: assert on state **re-read from the database**, not on the handler's return value alone. Mapping errors and constraint violations only surface there.
- A retryable command gets an idempotency test: run it twice, assert exactly one resulting row.
- A concurrency-sensitive flow simulates the conflict — two loads, two saves — and asserts the loser behaves.

## Read side

- A query must be side-effect free. If a query test changes state, that is a CQRS violation, not a test problem.
- A unit test over an in-memory sequence runs LINQ-to-Objects and can pass on a query the SQL provider cannot translate. Anything translation-sensitive needs a test against real PostgreSQL.

## Contracts

- Types under `shared/ModularMonolith.Contracts` are an external API. A shape change should break a test before it breaks a consumer.
- An integration event contract carries primitives only, and must stay serialisable.

## Architecture tests

`ModuleBoundaryTests` enforces three rules over every module present:

1. Every project under `src/Modules/` is a declared dependency of the host.
2. A module's domain references neither the mediator nor the ORM.
3. No module reaches into another module's internals, though its contracts are open.

Each has a test that fails against a deliberately broken fixture, so the rule is proven to bite rather than passing vacuously. **Add a convention, add its test in the same change.** An architecture violation fails the build; it never warns, because a warning is a future violation.

## The generator's own tests

The module generator is covered by scripts under `.template/module/`, not by the test suite — they generate into a scratch copy and never write to the tracked tree. Run them after changing the template, the wrapper or anything in the shared kernel the template depends on:

```bash
for s in verify verify-template-engine verify-wrapper verify-wrapper-rollback verify-solution-filter verify-migration verify-ci-job; do bash .template/module/$s.sh || echo "FAILED: $s"; done
```

`verify-migration.sh` needs Docker. The CI job regenerates a throwaway module on every change, so a shared-kernel change that breaks the template fails the build that caused it.

## Determinism

- Inject `TimeProvider`. A test that calls `DateTime.UtcNow` flakes at a month boundary.
- Seed generated data when a failure needs to be reproducible.
- Never synchronise with `Task.Delay`. Await the actual signal.
