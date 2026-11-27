# CONTEXT — tenant-aware-persistence

Feature-scoped glossary. Roles and terms used in `spec.md` come from here verbatim.

## Glossary

### Roles

- **Service engineer** — builds a service from this skeleton and adds modules to it. Reads the
  SharedKernel to learn how tenancy works, and relies on it to make the wrong thing hard.
- **Module author** — a service engineer working inside one module. Writes handlers and a
  `DbContext`, and must not have to think about which tenant's database is in play.
- **Operator** — deploys and runs a service built from the skeleton. Runs the migration pass,
  watches health, and is the one who sees a tenant failing.
- **API caller** — the authenticated client of a service built from the skeleton. May be a person
  through a front end, or another service.

### Approval roles

These do not act in the system; they sign off on what is built. They appear in the architecture
document's stakeholder table and nowhere in the acceptance criteria.

- **Tech Lead** — approves the architecture document.
- **Security Lead** — approves the tenant isolation boundary. Required here because the
  specification classifies the data confidential and the failure mode is silent.

### Domain terms

- **Tenant** — a customer of the service, whose data lives in its own database. Identified by a
  stable identifier carried on every request.
- **Tenant registry** — the record of which tenants exist, whether each is enabled, and where its
  database is. Lives in the admin database, which is the one database not owned by a tenant.
- **Tenant scope** — the span of work carried out for exactly one tenant. A request is one; so is
  one message being consumed, and one iteration of the migration pass. A scope keeps its tenant for
  its whole life and cannot be moved to another. Scopes may nest: work inside one tenant's scope may
  open a child scope for a different tenant, which is how work for several tenants is carried out.
- **Tenant-scoped operation** — any work that reads or writes a tenant's data. It is only valid
  inside a tenant scope.
- **Enabled tenant** — a tenant the service currently serves. A disabled tenant is skipped by the
  migration pass and refused at the edge, within the registry's staleness window.

- **Concurrently active tenant** — a tenant with work in flight at a given moment. Distinct from a
  tenant merely *held*: a held tenant that is idle costs an empty pool and no connections, which is
  why the number held is uncapped while the number concurrently active is what capacity is planned
  against.

- **Registry staleness window** — how long the service may keep serving a tenant after the registry
  stopped listing it as enabled. It exists because the registry is not read on every request. The
  window runs from when the entry was cached, not from when it was last used.

- **Per-tenant runner** — the means the skeleton provides for carrying out background work across
  tenants: one child scope per tenant, processed one at a time, under the same failure policy as the
  migration pass.
- **Module** — an independent part of the monolith, owning its schema inside every tenant database.
- **Admin database** — holds the tenant registry. Not per-tenant; migrated once, before any tenant.
