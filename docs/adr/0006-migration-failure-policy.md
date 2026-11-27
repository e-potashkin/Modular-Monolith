---
status: Accepted
owner: "Eugene Potashkin"
reviewers: []
updated_at: "2026-11-27"
feature_size: "XL"
ticket: ""
---

# 0006 — Stop on the first tenant, continue after one has succeeded

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin

## Context

With database per tenant, one migration pass applies every module's migrations to every tenant
database. A pass over fifty tenants will eventually fail partway. What it does then is the
behaviour operators rely on during a deployment, and no library provides it — the loop is
hand-rolled, so the policy is ours to choose.

Two different failures wear one name here:

- **Systemic** — a defective migration or a code error. It will fail for every tenant, so
  attempting it across the estate spreads damage without learning anything new.
- **Per-tenant** — an unreachable database, a missing grant, data that violates a new constraint.
  It affects one tenant, and stopping the pass strands every healthy tenant behind it.

## Decision drivers

- A deployment must fail loudly when anything did not migrate.
- One sick tenant should not hold back a healthy estate; at scale that turns every deployment
  into a hostage negotiation with the least healthy tenant.
- A systemic failure should cost as little blast radius as possible.
- The skeleton has to be simple enough that an operator can predict it under pressure.

## Considered options

1. **Stop on the first tenant, continue after one has succeeded.**
2. **Fail closed** — the first failure anywhere stops the pass.
3. **Continue always**, collect failures, report at the end.
4. **Pre-flight then apply** — connect to every tenant first, abort before any change.

## Decision outcome

**Chosen: Option 1.** A failure with no prior success is treated as systemic and stops the pass
at once, before anything has been applied anywhere. A failure after at least one tenant has
succeeded is recorded, the pass continues with the remaining tenants, and the process exits
non-zero with a per-tenant report.

Option 2 was rejected because the tenant ordering is alphabetical, so which tenants get stranded
behind a sick one is arbitrary — and the usual response under deployment pressure is to disable
the failing tenant just to get the deploy through, which is a worse decision made in a hurry.
Option 3 was rejected because it attempts a known-bad migration against the whole estate. Option 4
is complementary rather than alternative: it would catch unreachable databases earlier, but says
nothing about a failure during application, so it still needs one of the others underneath. It
remains available as a later addition.

**The heuristic is not classification.** A systemic failure that happens to spare the first tenant
will still be attempted against the rest. The rule buys a cheap, predictable cap on blast radius,
not a diagnosis.

## Consequences

**Positive**
- A defective migration stops after one tenant.
- A single unreachable tenant does not block the other forty-nine.
- The deployment fails either way, because the exit code is non-zero whenever any tenant failed.

**Negative**
- **The policy assumes backward-compatible migrations.** Between a partial failure and its fix the
  estate is mixed: some tenants on the new schema, some on the old, one application version serving
  both. A migration that drops or renames a column breaks the tenants that have not migrated.
  Expand first, contract in a later release. This is a real constraint on how migrations are
  written, not a footnote.
- A tenant can be left migrated for some modules and not others, because the per-tenant loop
  applies modules in order and stops at the first failing one. No single rollback undoes that.
- The first tenant alphabetically carries more risk than the others.

**Neutral**
- Pre-flight validation can be added later without changing this policy.
- The runner applies tenants sequentially, so the policy never races with itself.

## Links

- Idea brief: [[../idea-brief.md]]
- Architecture map: [[../architecture-map.md]]
- Related ADR: [[0003-database-per-tenant]], [[0004-module-owned-migrations]]
