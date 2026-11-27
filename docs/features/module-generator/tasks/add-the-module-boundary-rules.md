---
id: T5
title: "Add the module boundary rules and the wiring-completeness rule"
layer: "tests"
deps: ["T2"]
blocks: ["T15"]
acs: ["AC-03"]
files_hint: ["tests/ModularMonolith.ArchitectureTests/"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---

# T5 — Add the module boundary rules and the wiring-completeness rule

## Place in the sequence

- **Blocked by:** T2 — Replace the module contract with an instance interface and a base class · **Blocks:** T15 — Produce the Orders module with the generator · **Wave:** 3 — parallel with the template branch; needs only the contract from T2.
- **Lane:** own lane.

## Why (user story)

> **As a** module author
> **I want** the generated module to arrive with a working example reaching every layer, and with
> the boundary rules already checked by tests
> **So that** I copy a correct pattern rather than reconstructing one from prose
>
> — `spec.md §4, US-02, verbatim` · full text: [spec.md](../spec.md)

Makes the rules CLAUDE.md records enforceable before any module exists to break them.

## Inlined context

> The boundary rules live in the existing architecture-test project rather than being generated into each module, so a module written by hand is covered and deleting a module's own tests cannot delete a rule. The suite finds modules the same way the host does, and carries one further rule: every project under `src/Modules/` must be a declared dependency of the host.
>
> — `sad.md §4, choice 5, verbatim` · full text: [sad.md](../sad.md)

> Rules 1, 2, 4, 5 and 6 are conventions today: `src/Modules/` is empty, so a scan has nothing to inspect and would pass vacuously. The first module must bring those tests with it.
>
> — `CLAUDE.md §Which of these a test actually enforces, abridged` · full text: [CLAUDE.md](../../../CLAUDE.md)

> **Hard rule:** A vacuous pass remains possible while `src/Modules/` is empty; the suite is only meaningful once the first module exists.
>
> — `adr/0004 §Consequences, verbatim` · full text: [0004-one-boundary-suite-scanning-every-module.md](../adr/0004-one-boundary-suite-scanning-every-module.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-03 — domain invariant violation

> **Given** any module present in the repository, generated or written by hand, whose domain layer
> has been made to depend on the mediator library, or which reaches into another module's internals
> **When** the test suite runs
> **Then** the repository-wide boundary suite, which scans every module present, fails and names
> both the module and the rule that was broken
>
> — `spec.md §5, AC-03, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Reference the host from the architecture-test project so its dependencies are reachable
- [ ] Discover modules the way the host does, rather than referencing each module
- [ ] Add the rule: every project under `src/Modules/` is a declared dependency of the host
- [ ] Add the rule: a module's domain references neither the mediator nor the ORM
- [ ] Add the rule: no module references another module's internals
- [ ] Make each failure name both the module and the rule

## Edge cases

| Case | Behaviour |
|---|---|
| `src/Modules/` empty | Rules pass vacuously; this is expected until the first module exists |
| A module project on disk that the host does not declare | The completeness rule fails, naming it |
| A module referencing another module's contracts project | Allowed — contracts are the sanctioned route |

## Definition of Done

- [ ] Each rule has a test that fails against a deliberately broken fixture
- [ ] The completeness rule fails for an unwired module project
- [ ] The suite names both module and rule on failure
- [ ] lint + vet clean
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
