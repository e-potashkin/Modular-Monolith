---
id: T14
title: "Write down what a module author must do, and what they must never do"
layer: "docs"
deps: ["T10"]
blocks: []
acs: ["AC-06"]
files_hint: ["AGENTS.md", "docs/architecture-map.md"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "todo"
step: ""
---

# T14 — Write down what a module author must do, and what they must never do

## Place in the sequence

- **Blocked by:** T10 — host composition · **Blocks:** — · **Wave:** 5 — describes what the other tasks built.
- **Lane:** own lane.

## Why (user story)

> **As a** module author
> **I want** to read and write my module's data without writing anything about tenants
> **So that** I cannot reach another tenant's data by forgetting something
>
> — `spec.md §4, US-01, verbatim` · full text: [spec.md](../spec.md)

Delivers the part of that story that survives this increment: the next module author inherits the rule rather than rediscovering it.

## Inlined context

> A module's persistence is two lines, neither of which mentions tenants. Adding a module does not
> require understanding how tenancy works.
>
> — `adr/0009 §Consequences, verbatim` · full text: [ADR-0009](./adr/0009-one-registration-call-per-module-context.md)

> **Hard rule:** the exemption list for non-tenant endpoints lives in the host. A new probe that
> nobody exempts is refused until someone notices.
>
> — `sad.md §11, R3, verbatim` · full text: [sad.md](../sad.md)

> No bound holds across copies of the service. The per-tenant bound times the copy count is the
> real figure, and no copy knows that count.
>
> — `sad.md §11, R1, abridged` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — documentation only.

## Acceptance criteria

### AC-06 — happy path

> **Given** a module author who has written a query with no mention of tenants
> **When** that query runs for a caller of one tenant
> **Then** it returns only that tenant's records, and the author wrote nothing to make that so
>
> — `spec.md §5, AC-06, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Document the two lines a module writes for persistence, and that it writes nothing else about tenants — `AGENTS.md`
- [ ] Document the runner as the only way background work acts for tenants, with its failure policy
- [ ] Document the exemption list: where it lives, and that forgetting to exempt refuses loudly by design
- [ ] Document the capacity rule, that no bound holds across copies, and when a connection proxy becomes necessary
- [ ] Update the persistence convention in the architecture map to match what was built — `docs/architecture-map.md`

## Edge cases

| Case | Behaviour |
|---|---|
| A module author reads only this document | They can add a module correctly without opening any decision record |
| The implementation diverges from what is written | The document is wrong and is fixed — it describes, it does not aspire |
| A reader wants the reasoning rather than the rule | The document links the decision records rather than restating them |

## Definition of Done

- [ ] A reader can add a tenant-aware module from this document alone
- [ ] Every rule written is one the code actually enforces — no aspirations
- [ ] The architecture map's persistence convention matches the built behaviour
- [ ] No employer or vendor information anywhere in what was added
- [ ] lint + format clean
