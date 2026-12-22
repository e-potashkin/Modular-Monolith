---
id: T18
title: "Rewrite AGENTS.md and the rule files to describe the two modules"
layer: "docs"
deps: ["T9", "T13", "T15"]
blocks: ["T20"]
acs: ["AC-15", "AC-16b", "AC-14"]
files_hint: ["AGENTS.md", ".claude/rules/system-design.md", ".claude/rules/security.md", ".claude/rules/testing.md", ".claude/rules/database.md", ".claude/rules/performance.md", ".claude/rules/csharp.md"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T18 — Rewrite AGENTS.md and the rule files to describe the two modules

## Place in the sequence

- **Blocked by:** T9 — Discontinue a product and publish the module event from a domain-event handler · T13 — Cancel the open orders for a discontinued product in one save · T15 — Rewrite the generator's sample to the flat shape · **Blocks:** T20 — Fail the build when a retired term reappears · **Wave:** 7 — after the code it describes exists: the publisher (T9), the reaction (T13) and the sample (T15).
- **Lane:** own lane: `AGENTS.md` and `.claude/rules/`. It runs beside T16 and T19.

## Why (user story)

> **As a** module author
> **I want** the example modules to show a readable domain model, a flat handler and both ways one
> module reaches another
> **So that** I can copy them into my own module without copying machinery I do not need
>
> — `spec.md §4, US-08, verbatim` · full text: [spec.md](../spec.md)

This task makes what a module author reads agree with what they copy.

## Inlined context

> This feature rewrites parts of the rule files. The complete list: 1. the guard predicate becomes a
> transition method that returns the reason (ADR-0008); 2. the factory checks nothing; 3. the rule
> that a retried command must be safe to repeat is removed, with its test rule in `testing.md`
> (ADR-0006); 4. the concurrency token is removed, in `AGENTS.md` and `database.md` (ADR-0007); 5. the
> dispatcher stops at the first failing domain-event handler and fails the request, and the dispatch
> result and rule R7 are removed (ADR-0004, ADR-0005); 6. «through its contracts or an integration
> event» becomes «a service contract or a module event», in `system-design.md` and rule 4 of
> `AGENTS.md` (ADR-0003); 7. «a query takes no validator» becomes «a query takes a validator only for
> the shape of its input», in `system-design.md` and two places in `csharp.md`; 8. the recorded opt-
> outs become three, in `security.md` and `AGENTS.md` (ADR-0014). `database.md` keeps «migrations must
> be backward compatible». «Event handlers must be idempotent» stays as written.
>
> — `sad.md §2, conventions, override list, abridged` · full text: [sad.md](../sad.md)

> Conventions with a worked instance — target: 6 of 6 of the new list: a factory, a transition method
> a handler returns from, an aggregate owning a child collection, a domain event reaching a handler
> (the Catalog handler that publishes the module event when a product is discontinued), a service
> contract call, and a module event reaching another module.
>
> — `spec.md §7, «Conventions with a worked instance», abridged` · full text: [spec.md](../spec.md)

> A rule file or `AGENTS.md` keeps a statement this feature retires, so what a module author reads
> contradicts what they copy. The edit list is the eight points of §2 and spans seven files: the six
> that AC-16b names and `csharp.md`. The search test finds retired terms and not rewritten sentences.
>
> — `sad.md §11, risk row 1, abridged` · full text: [sad.md](../sad.md)

> Every endpoint of both modules is open to an unauthenticated caller, as the Orders example already
> is. The shared closed default is unchanged for anything that does not opt out. The recorded opt-outs
> become three: the Catalog example, the Orders example and the generator's sample.
>
> — `spec.md §1 and §6.1, AuthZ/AuthN impact, abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-15 — the modules teach the simple shape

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
> — `spec.md §5, AC-15, verbatim` · full text: [spec.md](../spec.md)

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

### AC-14 — authorization, none by decision

> **Given** a calling service that presents no credentials
> **When** it uses any capability of the Catalog or of Orders
> **Then** the system serves it exactly as it serves any other caller, because both example modules
> opt out of authentication by a recorded decision; and a module capability that does not opt out
> still refuses an unauthenticated caller, because the skeleton's closed default is unchanged
>
> — `spec.md §5, AC-14, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Apply the eight override points one by one, and tick each in the pull request description
- [x] `AGENTS.md`: replace the section «Orders is the worked example» and its table with the six conventions and where each is shown (`Product.Add` / `Order.Place`; `Product.Discontinue` returned by `DiscontinueProductCommandHandler`; `Order.Lines`; the Catalog handler that publishes `ProductDiscontinuedModuleEvent`; `IProductCatalog` called by `PlaceOrderCommandHandler`; the Orders handler of `ProductDiscontinuedModuleEvent`)
- [x] `AGENTS.md`: update the layout, rule 4, the list of boundary rules (R7 removed, the cycle rule added), the authentication bullet (three opt-outs) and the concurrency-token row
- [x] `.claude/rules/system-design.md`: rewrite CQRS (query validator rule; no idempotent-retry rule), Domain model (factory checks nothing; transition method returns the reason), Events (stop at the first failure and fail the request; module events; integration events for service-to-service messaging only) and Module boundaries (service contract or module event; no cycle)
- [x] `.claude/rules/security.md` (three opt-outs), `testing.md`, `database.md`, `performance.md`, `csharp.md` (two places on query validators): remove every retired statement
- [x] Keep «migrations must be backward compatible» and «event handlers must be idempotent» as written. State that a request can report failure although its change is stored
- [x] Write no employer, vendor, product or internal-path name

## Edge cases

| Case | Behaviour |
|---|---|
| A rewritten sentence that no retired term marks | The search test of T20 does not find it; check the eight points by hand |
| «Those two are the whole of it» | Becomes three: the Catalog example, the Orders example and the generator's sample |
| The page-number list above 10,000 products | `performance.md` keeps saying a larger catalog reads by the last product seen |
| `AGENTS.md` and a rule file disagree | `AGENTS.md` wins and the rule file is corrected |

## Definition of Done

- [x] each of the eight override points is present in the file the SAD names for it
- [x] the conventions table has six rows and each named type exists in the code
- [x] `grep -niE 'xmin|concurrency token|IDomainEventDispatchResult|SaveReportingFollowUpFailure|ReraisePlaced|caller reference|R7' AGENTS.md .claude/rules/*.md` finds nothing
- [x] `security.md` and `AGENTS.md` both record three opt-outs
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
