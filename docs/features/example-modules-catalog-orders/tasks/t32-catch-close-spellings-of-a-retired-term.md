---
id: T32
title: "Catch the close spellings of a retired term"
layer: "tests"
deps: []
blocks: ["T34"]
acs: ["AC-16b"]
files_hint: ["tests/ModularMonolith.ArchitectureTests/RetiredTerms.cs", "tests/ModularMonolith.ArchitectureTests/RetiredTermsTests.cs"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T32 — Catch the close spellings of a retired term

Follow-up to the second review of 2026-12-22: [review-2026-12-22-2.md](../_review/review-2026-12-22-2.md).

## Findings to resolve

### F31 — [stage-2] The retired-terms search misses close spellings

- **Where:** `tests/ModularMonolith.ArchitectureTests/RetiredTerms.cs:44-54`
- **Touches:** AC-16b
- **Severity:** minor. Confirmed at runtime. No leftover exists today.
- **Problem:** It misses `concurrency-token`, `concurrencyToken`, `UseXminAsConcurrencyToken`, `[Timestamp]`, `follow up`, `dispatch-result` and `dispatchResult`.
- **Fix:** Widen the pattern and add one test argument for each spelling.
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

- [x] The search fails on each spelling the review names and passes on the repository.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
