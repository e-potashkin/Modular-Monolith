---
status: Accepted
owner: "Eugene Potashkin"
reviewers: []
updated_at: "2026-11-27"
feature_size: "XL"
ticket: ""
---

# 0002 — Organize the system as a modular monolith with per-module layers

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin

## Context

The skeleton exists so a new service starts with module boundaries already in place rather than
adding them once the code has grown too tangled to separate. The structure chosen here is the
thing every future module copies, so it is effectively irreversible after the second module lands.

## Decision drivers

- Boundaries added later are rarely added at all.
- One deployable unit keeps operations simple while the team is small.
- Research across widely referenced open-source modular monoliths shows a dominant convention:
  one module, one database context, one schema, with the module registered through a single
  extension method.

## Considered options

1. **Modular monolith, five projects per module** — `Domain`, `Application`, `Infrastructure`,
   `Api`, `Contracts`, plus a shared kernel.
2. **Modular monolith, one project per module** — folders instead of projects for the layers.
3. **Microservices from the start** — each module its own deployable.

## Decision outcome

**Chosen: Option 1.** Separate projects make the layering a compile-time rule rather than a
convention: `Domain` cannot reference `Infrastructure` if there is no project reference to add.
A single project per module makes the same rule a matter of discipline, enforceable only by a
test. Microservices were rejected as premature — they impose network boundaries and operational
cost before anyone knows where the real seams are, and a modular monolith can be split later
precisely because the seams are already drawn.

## Consequences

**Positive**
- Layer violations fail the build rather than a review.
- A module can be extracted into its own service later; its boundary already exists.
- Matches the dominant open-source convention, so contributors recognise it.

**Negative**
- Five projects per module is a lot of files for a small module.
- Solution build time grows faster than with a project-per-module layout.

**Neutral**
- Architecture tests still enforce the rules that project references cannot express, such as one
  module not reading another's tables.

## Links

- Idea brief: [[../idea-brief.md]]
- Architecture map: [[../architecture-map.md]]
- Related ADR: [[0004-module-owned-migrations]]
