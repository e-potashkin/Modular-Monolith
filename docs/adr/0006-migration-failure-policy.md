---
status: Accepted
owner: "Eugene Potashkin"
reviewers: []
updated_at: "2026-12-22"
feature_size: "XL"
ticket: ""
---

# 0006 — Stop on the first target, continue after one has succeeded

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin
- **Amended:** 2026-12-22. The `core` schema is gone, so the first target is now the first module, by
  declared order and then by name. The policy is unchanged. One consequence is new: if that module
  fails, the pass stops and no other module migrates. Where this record names `core`, read "the
  first module".
- **Reworded:** 2026-11-27, when tenancy left the skeleton
  ([ADR-0011](./0011-tenancy-is-not-part-of-the-skeleton.md)). The policy is unchanged; what it
  iterates over is not. It was decided over tenant databases and now applies to migration
  targets — the `core` schema and one per module. Where the two differ, this record says so.

## Context

One migration pass applies every registered target's migrations to the service's database. A
target is a `DbContext` with its own schema: `core` first, then one per module. A pass will
eventually fail partway. What it does then is the behaviour operators rely on during a deployment,
and no library provides it — the loop is hand-rolled, so the policy is ours to choose.

Two different failures wear one name here:

- **Systemic** — a defective migration or a code error. It will fail for every target, so
  attempting it across the rest spreads damage without learning anything new.
- **Target-level** — a missing grant, or data that violates a new constraint in one schema. It
  affects one module, and stopping the pass strands every healthy module behind it.

## Decision drivers

- A deployment must fail loudly when anything did not migrate.
- One sick module should not hold back the rest.
- A systemic failure should cost as little blast radius as possible.
- The skeleton has to be simple enough that an operator can predict it under pressure.

## Considered options

1. **Stop on the first target, continue after one has succeeded.**
2. **Fail closed** — the first failure anywhere stops the pass.
3. **Continue always**, collect failures, report at the end.
4. **Pre-flight then apply** — open every target first, abort before any change.

## Decision outcome

**Chosen: Option 1.** A failure with no prior success is treated as systemic and stops the pass at
once, by throwing, before anything has been applied anywhere. A failure after at least one target
has succeeded is recorded, the pass continues with the remaining targets, and the process exits
non-zero with a per-target report.

Option 3 was rejected because it attempts a known-bad migration against every schema. Option 4 is
complementary rather than alternative: it would catch an unreachable database earlier, but says
nothing about a failure during application, so it still needs one of the others underneath. It
remains available as a later addition.

**Option 2's rejection no longer rests on what it did.** Over tenants, the argument was that
ordering is alphabetical, so which tenants get stranded behind a sick one is arbitrary — and that
the response under deployment pressure is to disable the failing tenant just to get the deploy
through. Over targets that argument is weaker: ordering is deliberate, `core` is always first at
order 0, and a module left unmigrated is a module whose endpoints fail rather than a customer
locked out. Option 1 is still chosen, now for the narrower reason that a deployment of several
modules should report every broken one in a single pass instead of one per attempt.

**The heuristic is not classification.** A systemic failure that happens to spare `core` will
still be attempted against every module. The rule buys a cheap, predictable cap on blast radius,
not a diagnosis.

## Consequences

**Positive**
- A defective migration that fails on the first target stops there.
- One failing module does not block the others.
- The deployment fails either way, because the exit code is non-zero whenever any target failed.
- `core` is always the first target, so a broken platform migration stops the pass before any
  module schema is touched.

**Negative**
- **The policy assumes backward-compatible migrations.** Between a partial failure and its fix the
  database is mixed: some schemas on the new version, some on the old, one application version
  serving both. A migration that drops or renames a column breaks the schemas that have not
  migrated. Expand first, contract in a later release. This is a real constraint on how migrations
  are written, not a footnote.
- The database can be left migrated for some modules and not others. No single rollback undoes
  that.
- Modules sharing a default order are applied in name order, so which module is attempted next
  after a failure is incidental.

**Neutral**
- Pre-flight validation can be added later without changing this policy.
- The runner applies targets sequentially, so the policy never races with itself.

## Links

- Idea brief: [[../idea-brief.md]]
- Architecture map: [[../architecture-map.md]]
- Related ADR: [[0004-module-owned-migrations]], [[0011-tenancy-is-not-part-of-the-skeleton]]
