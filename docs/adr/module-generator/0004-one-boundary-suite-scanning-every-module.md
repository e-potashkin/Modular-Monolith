---
status: Accepted
reviewers: ["Tech Lead"]
updated_at: "2026-11-27"
feature_size: "M"
---

# 0004 — Enforce the boundary rules in one suite that scans every module

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Project owner

## Context

`AGENTS.md` lists seven rules and states plainly that only one is enforced by a test, because
`src/Modules/` is empty and a scan would pass vacuously. It also states that the first module must
bring those tests with it. The generator is about to make modules cheap to create, so the gap
between the number of modules and the number of enforced rules is about to widen quickly.

## Decision drivers

- The quality goal that conventions are carried by tests rather than by memory.
- A rule that only a generated module carries is a rule a hand-written module escapes.
- Deleting a module's own tests must not delete a rule; the rules outlive any one module.
- The existing architecture-test project already holds the layering rules, so there is a place for
  these that is not a new place.

## Considered options

1. **Generate a boundary-test project into each module**, asserting the rules against itself.
2. **One repository-wide suite** that finds modules the way the host does and asserts the rules
   against each, plus a rule that every project under `src/Modules/` is wired into the host.
3. **Both** — a shared suite for repository-wide rules, plus per-module tests for rules only that
   module can express.

## Decision outcome

**Chosen:** Option 2. The rules are properties of the repository, not of any module, so they
belong somewhere that no module can remove. A scanning suite also covers the module this
generator did not create — including the hand-written ones that will exist whenever someone does
not use the generator, which is the case the per-module option silently misses.

Option 1 was the earlier choice and was reversed during review, because the
requirements simultaneously promised that deleting a module's own tests would not remove a rule —
a guarantee only a shared suite can make. Option 3 was rejected because the same rule asserted in
two places drifts, and no rule has yet been identified that only one module could express.

## Consequences

**Positive**
- A module written by hand is covered exactly as a generated one is.
- Deleting a generated module's tests cannot remove a rule.
- The rule count grows with the rules, not with the module count.

**Negative**
- The suite sees a module's assembly by depending on the host and discovering modules the same
  way the host does ([ADR-0002](./0002-discover-modules-from-the-dependency-manifest.md)), rather than by referencing each module directly — otherwise adding
  a module would mean a third wiring change. That mechanism alone would cover only *wired*
  modules, so the suite carries one further rule: every project under `src/Modules/` must be a
  declared dependency of the host. A module on disk that nobody wired in fails that rule instead
  of silently escaping every other one.
- A scanning suite reports a violation against a module by name rather than failing inside that
  module's own test run, so the failure is one step further from the author.
- A vacuous pass remains possible while `src/Modules/` is empty; the suite is only meaningful once
  the first module exists, which this feature also produces.
