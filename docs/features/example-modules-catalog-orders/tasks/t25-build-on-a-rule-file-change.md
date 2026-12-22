---
id: T25
title: "Run the tests when AGENTS.md or a rule file changes"
layer: "infra"
deps: []
blocks: ["T29"]
acs: ["AC-15", "AC-16b"]
files_hint: [".github/scripts/classify-changes.sh", ".template/module/verify/verify-change-classifier.sh", ".claude/rules/testing.md"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T25 — Run the tests when AGENTS.md or a rule file changes

Follow-up to the review of 2026-12-22: [review-2026-12-22.md](../_review/review-2026-12-22.md).

## Findings to resolve

### F5 — [stage-2] The automated build skips the tests that guard `AGENTS.md` and the rule files

- **Where:** `.github/scripts/classify-changes.sh:62`, `:78`
- **Touches:** AC-15, AC-16b
- **Severity:** should-fix. Confirmed.
- **Problem:** The script calls both paths prose, so a change to them alone skips the test job. `RetiredTermsTests` and `ModuleShapeTests` read those files. `verify-change-classifier.sh:78` and `:80` assert the wrong answer.
- **Fix:** Set `CODE=true` for `AGENTS.md` and `.claude/rules/*`. Correct the two expectations and `.claude/rules/testing.md:75`.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

### AC-15 (US-08) — the modules teach the simple shape

> **Given** a module author reading either example module
> **When** they open any command handler and the aggregate it changes
> **Then** they find the whole use case in one method with no handler base class, one plain save,
> no report of failed follow-up work and no handling of a concurrency failure. One step lives
> outside the command handler, and it is stated rather than hidden: discontinuing a product stores
> the change in the handler, and a domain-event handler beside it publishes the module event. The
> aggregate is
> built through one factory and changed only through transition methods; and the conventions table
> in the repository's rule set names where each of these is shown
>
> — `spec.md §5, AC-15, verbatim`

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

- [x] The classifier answers code=true and generator=false for AGENTS.md and .claude/rules/*, and verify-change-classifier.sh asserts it.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
