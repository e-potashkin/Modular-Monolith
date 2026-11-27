---
status: Accepted
owner: "Eugene Potashkin"
reviewers: []
updated_at: "2026-11-27"
ticket: ""
---

# 0011 — Tenancy is not part of the skeleton

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin
- **Supersedes:** [ADR-0003](./0003-database-per-tenant.md), [ADR-0007](./0007-per-tenant-data-source-not-context-pooling.md)

## Context

The skeleton carried multi-tenancy from its scaffold stage, and roadmap step 2 built it out in
full: a tenant registry, per-request tenant resolution, a connection pool per tenant, a per-tenant
background runner, and an isolation test against real databases. That work is complete and green,
on the branch `feature/tenant-aware-persistence`.

Two things then came to light.

**A survey of the field (2026-11-27).** Ten .NET modular-monolith reference repositories were read
at source. **None** implements tenancy — nine do not contain the word, the tenth only in a doc
comment about rate-limit partitions. What they spend their isolation budget on is a schema per
module inside one database. Only ABP and Finbuckle.MultiTenant address tenancy, and both are
*libraries a service adopts*, not templates a service is stamped from.

**How tenancy actually reaches the services this template is modelled on.** It arrives as a
package. The production service that informed this design references a multi-tenancy library and
implements a resolver against it; it does not carry a copy of the machinery. That is the decisive
fact: a template that copies tenancy into every new service produces exactly the duplication a
package exists to prevent, and a fix to the isolation boundary then has to be re-applied by hand in
every service stamped from it.

Measured at the point of the decision, tenancy was 49 of the 80 files in the SharedKernel.

## Decision drivers

- A fix to a shared isolation boundary should be published once, not re-applied per service.
- Tenancy's choices are product decisions, not template ones: database per tenant versus schema per
  tenant versus a discriminator column; the staleness window; the connection budget; how a database
  is named. A template should not settle those for a project that does not exist yet.
- The tenant registry is not the service's data. It belongs to whatever provisions tenants — in the
  modelled estate, an identity service. A skeleton that owns and migrates that table makes every
  service stamped from it believe it owns the tenant list, and two such services would then fight
  over one schema. That is unfixable while the registry lives inside the template.
- What a skeleton is actually for — modules, enforced boundaries, module-owned migrations, the
  error and identifier conventions, a real integration-test harness, CI — is none of that.

## Considered options

1. **Take tenancy out of the skeleton**, keeping the implementation on its branch as the reference
   a future package is built from.
2. **Keep it and name the assumption**, recording a removal list for projects that do not want it.
3. **Extract it in place** into an opt-in project set inside this repository.

## Decision outcome

**Chosen: Option 1.** The skeleton is modules, boundaries, migrations, conventions, tests and CI.
Tenancy comes back as a package when a project needs it, built from the branch.

Option 2 was taken first and reversed the same day. Naming the assumption does not fix the
duplication, and it leaves the registry-ownership problem in place. Option 3 is the right
destination but is the same work as Option 1 followed by packaging, and doing it inside the
skeleton keeps the skeleton depending on it in the meantime.

ADR-0003 chose database per tenant and rejected "single-tenant with a seam" on the ground that
"retrofitting tenancy means changing every context registration and the whole migration pipeline —
the work a skeleton exists to prevent." That reasoning holds only while tenancy must be
hand-written into each service. Against a package, the retrofit is a reference and a resolver, so
the premise no longer stands and the conclusion falls with it.

## Consequences

**Positive**
- The skeleton is the part every project needs, and nothing else.
- A project chooses its own isolation model instead of inheriting database per tenant.
- The registry stops being owned by a service that only reads it.
- The migration pass has one subject, so its failure policy is simpler to state and to test.

**Negative**
- A project that needs tenancy has work to do that the skeleton used to have done. The branch is
  the reference, and the ADRs behind it (the middleware seam, the one registration call, the
  per-tenant runner, the derived database name, modelling tenancy as a domain) remain the record of
  why each piece is shaped as it is.
- Until that package exists, a multi-tenant project starts by reading a branch.

**Neutral**
- ADR-0004 (module-owned migrations, each context's history table in its own schema) and ADR-0006
  (the migration failure policy) are unchanged. Both were only incidentally about tenants; the
  policy now has one subject rather than many.
- Authentication and authorization are likewise not shipped, and for the same reason: they are
  decisions of the service.

## Links

- The implementation, preserved: branch `feature/tenant-aware-persistence`
- Field survey: `docs/features/tenant-aware-persistence/_review/review-2026-11-27.md` on that branch
- Superseded: [[0003-database-per-tenant]]
- Unaffected: [[0004-module-owned-migrations]], [[0006-migration-failure-policy]]
