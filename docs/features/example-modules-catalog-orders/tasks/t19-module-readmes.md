---
id: T19
title: "Write the Catalog and Orders READMEs and mark the old spec superseded"
layer: "docs"
deps: ["T9", "T13"]
blocks: ["T20"]
acs: ["AC-14", "AC-15"]
files_hint: ["src/Modules/Catalog/README.md", "src/Modules/Orders/README.md", "docs/features/orders-write-side/spec.md"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T19 — Write the Catalog and Orders READMEs and mark the old spec superseded

## Place in the sequence

- **Blocked by:** T9 — Discontinue a product and publish the module event from a domain-event handler · T13 — Cancel the open orders for a discontinued product in one save · **Blocks:** T20 — Fail the build when a retired term reappears · **Wave:** 7 — after both modules are complete.
- **Lane:** own lane. It runs beside T16 and T18.

## Why (user story)

> **As a** module author
> **I want** the example modules to show a readable domain model, a flat handler and both ways one
> module reaches another
> **So that** I can copy them into my own module without copying machinery I do not need
>
> — `spec.md §4, US-08, verbatim` · full text: [spec.md](../spec.md)

This task states, where a module author reads it, what each module shows and which costs the example accepts.

## Inlined context

> Discontinuing products without permission is possible by design. The example must not be deployed
> where it can be reached. A reviewer confirms that the decision is stated where a module author reads
> it and that the closed default is untouched.
>
> — `spec.md §6.1, abuse cases and security review, abridged` · full text: [spec.md](../spec.md)

> A request can report failure although its change is stored (ADR-0004). A calling service that
> retries then discontinues an already discontinued product, or places a second order (ADR-0006).
> Accepted by the owner. The module READMEs and `system-design.md` state it.
>
> — `sad.md §11, risk row 6, abridged` · full text: [sad.md](../sad.md)

> Conventions with a worked instance — target: 6 of 6 of the new list: a factory, a transition method
> a handler returns from, an aggregate owning a child collection, a domain event reaching a handler
> (the Catalog handler that publishes the module event when a product is discontinued), a service
> contract call, and a module event reaching another module.
>
> — `spec.md §7, «Conventions with a worked instance», abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface. Each README lists its module's endpoints by path only and links `contracts/openapi.yaml` for the detail.

## Acceptance criteria

### AC-14 — authorization, none by decision

> **Given** a calling service that presents no credentials
> **When** it uses any capability of the Catalog or of Orders
> **Then** the system serves it exactly as it serves any other caller, because both example modules
> opt out of authentication by a recorded decision; and a module capability that does not opt out
> still refuses an unauthenticated caller, because the skeleton's closed default is unchanged
>
> — `spec.md §5, AC-14, verbatim` · full text: [spec.md](../spec.md)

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

## Checklist

- [x] `src/Modules/Catalog/README.md`: what the module owns; its endpoints; its contracts (`IProductCatalog`, `ProductVerdict`, `ProductDiscontinuedModuleEvent`); the command that adds a migration
- [x] `src/Modules/Orders/README.md`: rewrite it; remove every mention of the retry-safe command, the follow-up report and the race
- [x] Both: a section «What this example accepts, and a real service must not copy» with the four costs of spec §1, the unbounded reaction read, and the 500-after-stored case
- [x] Both: state that every endpoint is open by a recorded decision and that the example must not be deployed where it can be reached
- [x] Set `status: Superseded` in `docs/features/orders-write-side/spec.md` and add one line that names this feature

## Edge cases

| Case | Behaviour |
|---|---|
| A README that mentions a retired term | T20's search test fails if the term list covers READMEs |
| The accepted costs | All four are listed: a failing domain-event handler fails the request after the change is stored; two racing moves can both be stored; an undelivered module event is lost; an order placed or confirmed during a discontinuation can stay open |
| `docs/roadmap.md` | Not edited here: it is updated when the feature ships |

## Definition of Done

- [x] each README has the accepted-costs section with all four costs
- [x] each README states the open-by-decision rule and the deployment warning
- [x] `grep -niE 'FollowUp|follow-up|xmin|retry-safe|caller reference' src/Modules/*/README.md` finds nothing
- [x] `docs/features/orders-write-side/spec.md` frontmatter says `status: Superseded`
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
