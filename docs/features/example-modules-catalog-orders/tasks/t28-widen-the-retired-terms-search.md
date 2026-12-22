---
id: T28
title: "Catch every spelling of a retired term and correct the kernel example"
layer: "tests"
deps: []
blocks: ["T29"]
acs: ["AC-16b"]
files_hint: ["tests/ModularMonolith.ArchitectureTests/RetiredTerms.cs", "tests/ModularMonolith.ArchitectureTests/RetiredTermsTests.cs", "src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/IFeatureGatedRequest.cs"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T28 — Catch every spelling of a retired term and correct the kernel example

Follow-up to the review of 2026-12-22: [review-2026-12-22.md](../_review/review-2026-12-22.md).

## Findings to resolve

### F9 — [stage-1] A kernel code example still shows the deleted caller reference

- **Where:** `src/SharedKernel/ModularMonolith.SharedKernel.Application/Messaging/IFeatureGatedRequest.cs:11`
- **Touches:** AC-16b
- **Severity:** should-fix. Confirmed.
- **Problem:** The example declares `PlaceOrderCommand(string Reference)`. `tests/ModularMonolith.ArchitectureTests/RetiredTerms.cs:41-58` misses it. The pattern also misses `DomainEventDispatchResult`, "dispatch result", "re-raise", `IsConcurrencyToken`, `IsRowVersion`, `ConcurrencyCheck` and "caller-reference".
- **Fix:** Correct the example. Widen the pattern and add one test argument for each spelling.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

### AC-16b (US-09) — the follow-up machinery is gone everywhere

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
> — `spec.md §5, AC-16b, verbatim`

## Definition of Done

- [x] The search fails on each spelling the review names and passes on the repository; the IFeatureGatedRequest example shows no caller reference.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
