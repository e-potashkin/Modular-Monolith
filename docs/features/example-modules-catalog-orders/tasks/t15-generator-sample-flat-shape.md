---
id: T15
title: "Rewrite the generator's sample to the flat shape"
layer: "app"
deps: ["T2", "T3"]
blocks: ["T18", "T20"]
acs: ["AC-18", "AC-16b"]
files_hint: [".template/module"]
owner: "Eugene Potashkin"
estimate: "L"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T15 — Rewrite the generator's sample to the flat shape

## Place in the sequence

- **Blocked by:** T2 — Answer every unhandled exception with one fixed 500 body · T3 — Stop domain-event dispatch at the first failure and delete the follow-up machinery from the kernel · **Blocks:** T18 — Rewrite AGENTS.md and the rule files to describe the two modules · T20 — Fail the build when a retired term reappears · **Wave:** 2 — after T3 (the sample uses the deleted kernel types) and T2 (the sample's closed-default test meets the new 500 answer).
- **Lane:** own lane: `.template/module/` only. It runs beside the module tasks.

## Why (user story)

> **As a** skeleton maintainer
> **I want** the follow-up machinery removed and the event bus added
> **So that** the shared kernel, the generator's sample and the rule files describe one simple
> shape
>
> — `spec.md §4, US-09, verbatim` · full text: [spec.md](../spec.md)

This task keeps the generator's sample in step with the kernel, so a generated module shows the same simple shape.

## Inlined context

> Aggregates follow the production shape: a factory that returns the aggregate and checks nothing, and
> transition methods that either make the move or return the reason. Every handler is a flat handler
> that stores its change with one plain save. The follow-up machinery, the caller reference with its
> retry recovery, and the concurrency token are deleted.
>
> — `spec.md §1, committed approach, abridged` · full text: [spec.md](../spec.md)

> Chosen: Transition method returns the reason — `Discontinue`, `Confirm` and `Cancel` return
> `ErrorOr<Success>`; the factory returns the aggregate directly. The handler cannot call the move
> without the check. Shape and range stay in the FluentValidation validator, which runs before the
> handler, so the factory has nothing left to check.
>
> — `adr/0008-return-the-refusal-reason-from-the-transition-method.md, Decision outcome, abridged` · full text: [adr/0008-return-the-refusal-reason-from-the-transition-method.md](../adr/0008-return-the-refusal-reason-from-the-transition-method.md)

> Chosen: Delete it everywhere — remove `IDomainEventDispatchResult`, its implementation,
> `SaveReportingFollowUpFailureAsync`, the follow-up mark, the re-raise, their errors, boundary rule
> R7 and its tests. Boundary rule R7 and its fixtures go in the same change, because a rule about a
> type that no longer exists cannot be kept.
>
> — `adr/0005-delete-the-follow-up-machinery.md, Decision outcome, abridged` · full text: [adr/0005-delete-the-follow-up-machinery.md](../adr/0005-delete-the-follow-up-machinery.md)

> The change is wide and must land together: the shared kernel, both modules, the template, its
> verification scripts and the automated build. A generated module must stay equal to the template
> (`verify-parity.sh`).
>
> — `sad.md §11, risk row 3, abridged` · full text: [sad.md](../sad.md)

> Every endpoint of both modules is open to an unauthenticated caller, as the Orders example already
> is. The shared closed default is unchanged for anything that does not opt out. The recorded opt-outs
> become three: the Catalog example, the Orders example and the generator's sample.
>
> — `spec.md §1 and §6.1, AuthZ/AuthN impact, abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes. The generator writes no migration, by design.

## API contract

Internal — no API surface in this repository. The sample endpoint a generated module carries keeps `[AllowAnonymous]` and its `// SAMPLE: delete this file` header.

## Acceptance criteria

### AC-18 — the generated module shows the same shape

> **Given** a skeleton maintainer generating a new module
> **When** the generator finishes
> **Then** the sample it wrote builds, its handler is a flat handler with one plain save, its
> aggregate uses a factory and a transition method, and the generator's own verification scripts
> pass
>
> — `spec.md §5, AC-18, verbatim` · full text: [spec.md](../spec.md)

### AC-16b — the follow-up machinery is gone everywhere

> **Given** the repository after this feature
> **When** a skeleton maintainer searches the modules, the shared kernel, the generator's sample
> and the rule files
> **Then** they find no follow-up report on the save, no dispatch result, no follow-up mark, no
> re-raise, no caller reference and no concurrency token, and the boundary rule that required a
> handler to take the dispatch result is removed together with its test. The rule files no longer
> contradict the modules: they describe a factory that checks nothing, a transition method whose
> reason the handler returns, a service contract or a module event between modules, and integration
> events for service-to-service messaging only. The same search covers the rule files literally:
> `AGENTS.md`, `system-design.md`, `security.md`, `testing.md`, `database.md` and `performance.md`
> no longer mention a concurrency token, a handler for its failure, a caller reference, or a rule
> that a retried command must be safe to repeat
>
> — `spec.md §5, AC-16b, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Rewrite the sample aggregate: one factory that returns the aggregate and checks nothing, one transition method that returns `ErrorOr<Success>` — `.template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Domain/`
- [x] Rewrite the sample handler flat with one `SaveChangesAsync`; remove `IDomainEventDispatchResult`, the follow-up error and every comment about follow-up work — `…ModuleName.Application/Commands/`, `…ModuleName.Domain/Errors/`
- [x] Move the shape checks the factory held into the sample validator
- [x] Rewrite the sample tests to the new shape, including the closed-default test — `.template/module/content/src/Modules/ModuleName/tests/`
- [x] Rewrite the sample README: no follow-up report, no dispatch result, no retry-safe command — `.template/module/content/src/Modules/ModuleName/README.md`
- [x] Keep every sample marker; keep symbol substitution intact (`ModuleName`, `EntityName`)
- [x] Run every script: `for s in .template/module/verify/verify*.sh; do bash "$s" || echo "FAILED: $s"; done`, and `bash .template/module/ci-generate-and-build.sh`. Correct a script only where it asserts the retired shape

## Edge cases

| Case | Behaviour |
|---|---|
| A generated module | Builds; its suites that need no database pass; it turns `SampleMarkerTests` red until its author replaces the samples — that is the rule working |
| `verify-parity.sh` | A generated module is exactly the template with its symbols substituted |
| The template mentions a retired term | T20's search test fails: the search covers `.template/` |
| The sample endpoint | Stays open with `[AllowAnonymous]`: it is one of the three recorded opt-outs |
| The generator's behaviour | Unchanged: `create-module.sh` writes no migration and the forwarder gains no rule |

## Definition of Done

- [x] all eight `verify*.sh` scripts and `ci-generate-and-build.sh` exit 0
- [x] the generated sample handler has one `SaveChangesAsync`, no base class and no follow-up code
- [x] the generated sample aggregate has one factory and one transition method that returns `ErrorOr<Success>`
- [x] `grep -rniE 'IDomainEventDispatchResult|SaveReportingFollowUpFailure|FollowUp' .template` finds nothing
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
