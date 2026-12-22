---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
ticket: "none — roadmap step 10"
---

# 0013 — Forbid cycles among module contract dependencies with a full graph check

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Eugene Potashkin (owner). The rule was decided in `spec.md` AC-17; how it detects a cycle was chosen in the `design` walk on 2026-12-22.

## Context

Until now the boundary suite ran over one module, so its isolation rule guarded a boundary nobody crossed. Orders now references the Catalog's `Contracts` project. `spec.md` AC-17 adds a rule over every module present: the dependencies modules take on each other's contracts form no cycle. The suite already reads each module's declared project references from its project files. Rule R7 leaves with the follow-up machinery (ADR-0005).

## Decision drivers

- AC-17: the suite fails if the Catalog depends on any part of Orders, and for any two modules that reference each other.
- `spec.md` §6: 0 cycles among the contract dependencies of every module present, with a deliberately broken fixture for each direction.
- Quality goal 2 (boundary integrity).

## Considered options

1. **Full cycle check on the graph** — one node per module, one arrow for each declared reference to another module's `Contracts` project, and a search for a cycle of any length.
2. **Pair check only** — fail when two modules each reference the other's `Contracts` project.

## Decision outcome

**Chosen:** Full cycle check on the graph. The spec asks for no cycle, and a pair check passes a ring of three modules. The rule reads declared project references, as the isolation rule does, and its message names the modules on the cycle.

## Consequences

**Positive**
- The rule holds for any number of modules, including modules generated later.
- A module author who needs two-way traffic is pointed at a module event for one direction.

**Negative**
- A reference that is declared but unused still counts as an arrow.
- The rule is longer than a pair check, about 30 lines of graph search.

**Neutral**
- Four broken fixtures prove it. Three come from `spec.md` §6: the Catalog referencing Orders, Orders referencing the Catalog's internals (the existing isolation rule), and two modules referencing each other's contracts. The fourth is added here, because only it tells this check from a pair check: three modules whose contract references form a ring.
- The rule numbering in `AGENTS.md` is rewritten in the same change, because R7 is gone.

## Links

- Spec: [[../spec.md]]
- SAD: [[../sad.md]] §5
- Related ADR: [[0001-return-a-verdict-per-product-from-one-batch-service-contract-call]], [[0005-delete-the-follow-up-machinery]]
