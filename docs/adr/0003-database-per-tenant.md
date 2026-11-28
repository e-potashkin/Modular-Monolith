---
status: Superseded
owner: "Eugene Potashkin"
reviewers: []
updated_at: "2026-11-27"
feature_size: "XL"
ticket: ""
---

# 0003 — Give each tenant its own database

- **Status:** Superseded by [ADR-0011](./0011-tenancy-is-not-part-of-the-skeleton.md) on 2026-11-27
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin

## Context

The services this skeleton will start are multi-tenant. The isolation model decides the shape of
every database-context registration, the migration runner and the integration-test harness, so it
cannot be changed once modules are built on it.

## Decision drivers

- Tenant data must not leak across tenants, and the guarantee should not depend on every query
  being written correctly.
- The stack includes raw SQL and a query builder alongside EF Core.
- The skeleton should match how the services it seeds actually run.

## Considered options

1. **Database per tenant** — a tenant registry resolves a connection string per request.
2. **Row-level isolation** — a tenant column on every table plus EF Core global query filters.
3. **Single tenant, pluggable** — one database, with the seam left for tenancy later.
4. **Schema per tenant** — one database, one schema per tenant.

## Decision outcome

**Chosen: Option 1, database per tenant.** Row-level isolation was rejected on a concrete
technical ground rather than a preference: a global query filter is applied by EF Core only, and
the stack also reaches the database through raw SQL and a query builder, both of which bypass it.
That makes the isolation guarantee depend on reviewer vigilance, which is exactly what the
skeleton should remove. Single-tenant-with-a-seam was rejected because retrofitting tenancy means
changing every context registration and the whole migration pipeline — the work a skeleton exists
to prevent.

## Consequences

**Positive**
- For the relational store, isolation is enforced by the connection rather than by query
  construction, so a query cannot reach another tenant's rows however it is written.
- A tenant can be backed up, restored or relocated independently.

**Negative**
- **The guarantee covers the relational store only.** The cache, the document store and the blob
  store are single shared instances, so for those three, isolation depends on every key, filter and
  path being constructed with the tenant in it — which is precisely the reviewer-vigilance failure
  that row-level isolation was rejected for. Whatever the first module does with a cache key
  becomes the pattern every later module copies, so the skeleton must provide a tenant-scoped key
  helper rather than leaving it to discipline.
- The migration runner must loop every tenant database for every module; no library provides that
  loop, so it is bespoke work.
- Integration tests need at least two tenants to prove isolation, which makes runs slower.
- Partial failure midway through the loop has no established remedy; the policy is an open
  decision.

**Neutral**
- Tenant resolution is hand-rolled rather than taken from a library → see
  [[0005-pin-free-library-versions]] for the licensing reasoning that applies there too.

## Links

- Idea brief: [[../idea-brief.md]]
- Architecture map: [[../architecture-map.md]]
- Related ADR: [[0004-module-owned-migrations]]
