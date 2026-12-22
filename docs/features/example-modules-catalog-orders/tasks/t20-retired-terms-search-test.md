---
id: T20
title: "Fail the build when a retired term reappears"
layer: "tests"
deps: ["T13", "T15", "T18", "T19"]
blocks: []
acs: ["AC-16b"]
files_hint: ["tests/ModularMonolith.ArchitectureTests/RetiredTermsTests.cs"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T20 — Fail the build when a retired term reappears

## Place in the sequence

- **Blocked by:** T13 — Cancel the open orders for a discontinued product in one save · T15 — Rewrite the generator's sample to the flat shape · T18 — Rewrite AGENTS.md and the rule files to describe the two modules · T19 — Write the Catalog and Orders READMEs and mark the old spec superseded · **Blocks:** nothing · **Wave:** 8 — last, because it is red until the modules, the template, the rule files and the READMEs are clean.
- **Lane:** own lane: one new file in the architecture suite.

## Why (user story)

> **As a** skeleton maintainer
> **I want** the follow-up machinery removed and the event bus added
> **So that** the shared kernel, the generator's sample and the rule files describe one simple
> shape
>
> — `spec.md §4, US-09, verbatim` · full text: [spec.md](../spec.md)

This task turns «the follow-up machinery is gone everywhere» from a review finding into a test.

## Inlined context

> `spec.md` §7 counts 19 source files that mention the retired machinery. The scan of 2026-12-22 found
> 23 with a wider term list that includes migrations and READMEs. `plan-tests` fixes the term list of
> the search test; the target stays 0 either way.
>
> — `sad.md §11, risk row 11, abridged` · full text: [sad.md](../sad.md)

> Chosen: Delete it everywhere — remove `IDomainEventDispatchResult`, its implementation,
> `SaveReportingFollowUpFailureAsync`, the follow-up mark, the re-raise, their errors, boundary rule
> R7 and its tests. Boundary rule R7 and its fixtures go in the same change, because a rule about a
> type that no longer exists cannot be kept.
>
> — `adr/0005-delete-the-follow-up-machinery.md, Decision outcome, abridged` · full text: [adr/0005-delete-the-follow-up-machinery.md](../adr/0005-delete-the-follow-up-machinery.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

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

- [x] Add a test that scans `src/`, `shared/` and `.template/` (tests, `bin/` and `obj/` excluded) and the six rule files `AGENTS.md`, `system-design.md`, `security.md`, `testing.md`, `database.md`, `performance.md` — `tests/ModularMonolith.ArchitectureTests/RetiredTermsTests.cs`
- [x] Take the term list from `test-plan.md` when it exists. Otherwise use: `IDomainEventDispatchResult`, `SaveReportingFollowUpFailure`, `FollowUp`, `ReraisePlaced`, `DbUpdateConcurrencyException`, `xmin`, `OrderChangedConcurrently`, `IIntegrationEvent`, `IsValidTransition`, and for Orders the caller reference
- [x] Make the failure message name each file and line
- [x] Add a fixture test: the scan fails against a temporary file that holds one retired term
- [x] Follow `SampleMarkerTests` for how the suite finds the repository root and walks the tree

## Edge cases

| Case | Behaviour |
|---|---|
| A retired term in a test file | Not scanned: tests are excluded (spec §7) |
| `xmin` inside an unrelated word | Match whole identifiers, so an unrelated word does not fail the build |
| The scan reads no file | The test fails: a scan of nothing proves nothing |
| A retired term in `csharp.md` | Not in AC-16b's list of six; T18 cleans it and review checks it |

## Definition of Done

- [x] the test passes on the repository after T10, T12, T13, T15, T18 and T19
- [x] a fixture test proves the scan fails on one planted term and names the file
- [x] a test proves the scan visited at least one file in each tree
- [x] the count of source files that mention the retired machinery is 0 (spec §7)
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
