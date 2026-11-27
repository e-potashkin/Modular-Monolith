---
status: Accepted
owner: "Eugene Potashkin"
reviewers: []
updated_at: "2026-11-27"
feature_size: "L"
ticket: ""
---

# 0008 — Establish the tenant in request handling, before routing

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin

## Context

Every tenant-scoped operation needs a tenant before it touches data. Where that happens decides
whether a module can fail to have one. The failure mode is silent: code that proceeds without a
tenant, or with the wrong one, returns data rather than an error.

## Decision drivers

- A module author writes no tenancy code (spec §2, goal 1), so they must not be able to forget it.
- Requests that will be refused should be refused before their handler runs, so the refusal path
  stays short and its timing stays uniform (spec AC-02b).
- The service has endpoints that are deliberately not tenant-scoped: the liveness and readiness
  probes.

## Considered options

1. **Middleware, running for every request before routing**, with named exemptions.
2. **An attribute on controllers**, driving resolution for those marked.
3. **Lazily, inside data access**, when a module first asks for its data.

## Decision outcome

**Chosen: Option 1.** It is the only option where a module is not involved and therefore cannot
opt out. The list is of exemptions rather than inclusions on purpose: forgetting to exempt a new
probe breaks that probe loudly in development, whereas forgetting to include a new endpoint would
leak silently in production. The asymmetry is the point.

Option 2 was rejected because an opt-in isolation boundary is one refactor from being dropped and
nothing in the build would notice. Option 3 was rejected because the failure would surface deep in
a call stack, a request destined for refusal would still run its handler, and the refusal path's
duration would vary with what the handler did — which undercuts the criterion that unknown and
disabled tenants are refused indistinguishably.

## Consequences

**Positive**
- No module can skip tenant establishment, because no module participates in it.
- One place answers "how does the tenant get here".
- Refusals happen before handler work, so their cost is uniform and small.

**Negative**
- The exemption list lives in the host and must be kept current; a new non-tenant endpoint that
  nobody exempts is refused until someone adds it.
- Middleware ordering becomes load-bearing: it must run after whatever validates the credential
  and before anything that reads data.

**Neutral**
- Work that is not a request — background jobs, consumed messages — is unaffected and enters a
  tenant scope by its own route, covered by [ADR-0010](./0010-per-tenant-runner-for-background-work.md).

## Links

- Specification: [[../spec.md]] §5 AC-01, AC-02, AC-02b, AC-05
- Architecture document: [[../sad.md]] §4
- Related ADR: [[0009-one-registration-call-per-module-context]]
