---
status: Accepted
reviewers: ["Tech Lead"]
updated_at: "2026-11-27"
feature_size: "M"
---

# 0005 — Refuse to serve traffic without a module, and exempt the migration pass

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Project owner

## Context

With discovery in place ([ADR-0002](./0002-discover-modules-from-the-dependency-manifest.md)), a host that finds no module is indistinguishable at startup
from a healthy one: it boots, its health endpoints answer, and every request returns nothing
found. The module registry today has no guard for "assemblies were supplied, modules found: zero",
and the descriptor's only error path cannot be reached by a module that failed to be recognised.

## Decision drivers

- The first quality goal: the wiring is correct or the command fails. A silent zero is the
  failure this feature exists to remove.
- The skeleton's host also runs the migration pass as a start mode, and `src/Modules/` is empty
  today, so a rule applied to every start would stop the platform tables from being migrated.
- A misconfiguration should be visible at rollout, not discovered by a caller.

## Considered options

1. **Warn and continue** — log loudly, start anyway.
2. **Refuse on every start**, the migration pass included.
3. **Refuse to serve traffic, exempt the migration pass.**

## Decision outcome

**Chosen:** Option 3. A host with nothing to serve is misconfigured and should fail where
misconfiguration is normally caught, at rollout. Exempting the migration pass is not a loophole
but the recognition that migrating the platform tables is legitimate work for a service with no
module yet — which is exactly what this repository is today.

Option 1 keeps the failure. Option 2 is simpler to state but would prevent the skeleton as it
currently stands from migrating at all.

No configuration switch is added to disable the rule. An escape hatch in production code is a
thing deployments eventually set; the skeleton's own smoke test instead registers a trivial module
of its own, so the rule has no exception to carry.

## Consequences

**Positive**
- A mis-wired module fails at rollout rather than answering nothing in production.
- The refusal names what was searched and what was found, so the cause is in the failure itself.
- Production code carries no switch that can turn the guarantee off.

**Negative**
- The skeleton's smoke test must supply a module to boot a host at all, so the test covers a host
  with a module rather than a bare one.
- A deployment that legitimately wants a module-less service — none is known — would have to
  change code rather than configuration.
- The rule's two paths, serving and migrating, must stay distinguishable in the host's startup, so
  a future change to how start modes are chosen has to keep this distinction.
