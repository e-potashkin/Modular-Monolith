---
status: Accepted
owner: "Eugene Potashkin"
reviewers: []
updated_at: "2026-11-27"
feature_size: "L"
ticket: ""
---

# 0010 — Enter a tenant scope through a runner for work across tenants, and a pipeline hook for work within one

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin

## Context

Background work has no request and therefore no established tenant. A survey of how comparable
systems solve this found that the problem is two problems, and that treating it as one is where
designs go wrong:

- **Acting for every tenant** — a recurring job, an outbox pass. Something must iterate.
- **Acting for one tenant already named** — a consumed message carrying its tenant. Nothing
  iterates; the tenant arrives with the work.

Across the systems examined, the second case is handled by infrastructure in a pipeline hook that
the work itself never sees. The first is handled variously: an explicit loop over a scope
primitive, a host-owned scheduler that iterates for the job, or fan-out that turns one trigger into
one tenant-stamped message per tenant.

## Decision drivers

- A job must not be able to act for a tenant it did not name.
- The failure policy for work across tenants is already decided
  ([ADR-0006](../../../adr/0006-migration-failure-policy.md)); it should be implemented once, not
  by every job author.
- This increment has no message broker; it arrives in a later one.
- Ambient tenant state is documented as brittle in exactly this setting: one scheduler library
  preserves such state across job runs on a worker, and in another it failed to reach the job body
  at all. A scope-based tenant avoids that class of bug.

## Considered options

1. **A runner for the across-tenants case, and a pipeline hook for the within-one-tenant case.**
2. **A base class** for jobs that runs the body once per tenant.
3. **Each job scopes itself** using the primitive directly.
4. **A host-owned scheduler** that iterates tenants, with jobs merely declared.

Fan-out — one tenant-less trigger enqueuing one tenant-stamped message per tenant — is **not listed
as a considered option**, because this increment has no broker and so could not have taken it. It
is recorded below as the direction.

## Decision outcome

**Chosen: Option 1.** The runner opens a fresh child scope per tenant, sets the tenant once in that
scope, processes tenants sequentially, and applies the established failure policy. The pipeline
hook for consumed messages is specified now and built with the broker.

Option 2 has no precedent in any system examined, and would need a second mechanism for consumers,
which are not jobs. Option 3 leaves the failure policy to each author, and an unguarded loop — what
most people write — aborts every remaining tenant on the first exception. Option 4 inverts the
registration principle the skeleton follows, where a module contributes its own wiring and the host
only calls it.

**Direction, once a broker exists.** Fan-out is the better long-term shape: one entry path for jobs
and consumers alike, with per-tenant retry and failure isolation provided by the broker. Adopting
it later does not invalidate the runner — the runner becomes what enqueues.

A deliberate departure from one widely-used framework: its primitive changes an ambient tenant
value within the existing scope and nests. That is safe there only because its unit of work keys
contexts by connection string. Here a scope carries one tenant for its whole life, which is also
what the most recently updated multitenancy library for this platform now implements.

## Consequences

**Positive**
- The failure policy exists once, and matches the migration pass, so there is one rule to learn.
- "For this tenant" and "for every tenant" are different calls, so the choice is explicit at the
  call site.
- No ambient state, so none of the documented cross-job leakage applies.

**Negative**
- Two mechanisms rather than one, and they must share the scope primitive or the skeleton ends up
  teaching two answers to one question.
- Sequential processing means a slow tenant delays the tenants after it.
- The pipeline hook is specified but unbuilt, so this decision is only half-implemented until the
  broker arrives.

**Neutral**
- Moving to fan-out later does not invalidate the runner: the runner becomes what enqueues.
- The outbox under database-per-tenant is a harder problem than this decision covers. Most
  comparable systems do not support it at all; the one substantial implementation runs a dispatcher
  per tenant database, each pinned to a single node. That belongs to the increment that adds
  messaging and is recorded as a risk, not solved here.

## Links

- Specification: [[../spec.md]] §5 AC-07, AC-08, AC-09
- Architecture document: [[../sad.md]] §4, §6, §11
- Related ADR: [[../../../adr/0006-migration-failure-policy]]
