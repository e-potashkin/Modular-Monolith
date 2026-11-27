---
status: Superseded
owner: "Eugene Potashkin"
reviewers: []
updated_at: "2026-11-27"
feature_size: "L"
ticket: ""
---

# 0007 — Hold one connection pool per tenant and create data access objects per unit of work

- **Status:** Superseded by [ADR-0011](./0011-tenancy-is-not-part-of-the-skeleton.md) on 2026-11-27
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin

> **What survived, and what did not.** Tenancy left the skeleton, so the per-tenant data source
> this ADR chose has no subject here any more: there is one database, one connection string, and
> the provider's own pool. The reasoning below is kept because it is the evidence a multi-tenancy
> package will be built from, and it still refutes the design it was commissioned to falsify.
>
> One conclusion outlived its context and is now a skeleton convention in its own right: **context
> objects are created per unit of work and never pooled.** A module's `DbContext` is registered
> scoped, because a recycled context can carry state from one unit of work into the next. That
> rule is recorded in `CLAUDE.md` and enforced by `AddModuleDataAccess`, not by this ADR.
>
> The full tenancy implementation this ADR describes lives on the branch
> `feature/tenant-aware-persistence`.

## Context

With database per tenant, every request must reach a different database. An earlier draft of the
tenancy specification proposed a cache of EF Core `PooledDbContextFactory` instances, one per
tenant per module context, with a limit of twenty tenants evicted least-recently-used, and claimed
a hard limit of four connections per tenant.

A review commissioned specifically to falsify that design found the lever was the wrong one. The
two things called "pooling" here are unrelated. EF Core pools context **objects**; the PostgreSQL
driver pools **connections**, in a pool keyed by connection string that an EF factory neither owns
nor can release. Microsoft's documentation states it plainly: context pooling "is orthogonal to
database connection pooling, which is managed at a lower level in the database driver."

Three of the draft's guarantees therefore did not hold:

- **The connection limit was not enforced by anything.** The connection string came from the
  registry and was passed to the provider unchanged. A registered location with no pool setting
  yields the driver's default of 100 connections for that tenant, so twenty tenants meant up to
  two thousand connections, not eighty.
- **Eviction released nothing.** `PooledDbContextFactory` has no disposal; the driver's pool
  survives it.
- **The arithmetic counted one process.** It ignored running copies of the service, the registry's
  own connections, and the migration pass.

## Decision drivers

- A number in a specification must be one the service can actually hold to.
- The failure mode of getting tenancy wrong is silent, so recycled objects that could carry state
  between tenants are a risk with no compensating benefit here.
- An existing production service with the same model is available as evidence of what survives
  contact with operations.

## Considered options

1. **A cache of pooled context factories per tenant**, with a tenant count limit (the draft).
2. **A cache of one driver-level data source per tenant**, shared by all of that tenant's module
   contexts, with data access objects created per unit of work and discarded.
3. **No caching at all** — build the connection from the registry on each request and rely on the
   driver's implicit pooling, keyed by connection string.

## Decision outcome

**Chosen: Option 2.** The service holds one data source per tenant and builds it itself, forcing
the pool settings rather than inheriting whatever the registry row carries. Every module context
for that tenant shares it. Context objects are created per unit of work and thrown away; no context
pooling is used.

This is what makes a connection figure true: the service controls the pool, so a registered
location asking for fifty connections still yields four, and that is testable. Option 3 leaves the
figure to whoever wrote the registry row. Option 1 was rejected on the evidence above.

**Two deliberate departures from the production service studied.** It sets no pool size anywhere,
relying on a written convention instead; we force the figure, because a convention is not a bound.
It keys its data sources per context type, so its pools multiply by the number of modules; we share
one per tenant, which is the whole point of a tenant owning one database.

**One hard-won lesson adopted unchanged.** That service once evicted idle data sources on a timer
and removed the behaviour: disposal raced scopes that still held the pool, and requests failed when
opening a connection. The skeleton therefore releases a tenant's connections only when the registry
stops listing it or moves it, never on idleness or on a count, and only after work in flight has
finished. Idle connections are returned by the driver's own idle handling, which needs no help.

## Consequences

**Positive**
- The per-tenant connection figure is enforced by the service and can be asserted by a test.
- One pool per tenant rather than one per tenant per module.
- No recycled context objects, so no class of bug where state crosses a tenant boundary.
- Matches the documented guidance for this driver, which treats a data source per connection string
  as the recommended shape and direct connection-string use as discouraged.

**Negative**
- **No bound holds across running copies of the service.** Four per tenant per process multiplied
  by the number of copies is the real figure, and no process can know that number. The capacity
  rule in the specification is a documented calculation with an alert, not an enforced ceiling.
- An operator cannot tune one tenant's pool through the registry, because the service overwrites
  those settings. A large customer needing more connections needs a configuration change.
- Limiting a tenant to four concurrent database operations per process is a real concurrency
  ceiling; work beyond it waits and then fails rather than opening more connections.

**Neutral**
- The only bound that holds across every running copy is a per-database connection limit set when a
  tenant is provisioned. Provisioning is out of scope here; the specification names it as the path.
- Beyond the documented headroom, a connection proxy that multiplexes is required. That is the
  standard answer for this database at scale and is named rather than built.
- Context pooling can be revisited if a measurement ever shows object construction matters. Nothing
  in this decision prevents it; it simply is not the lever for connection count.

## Links

- Specification: [[../features/tenant-aware-persistence/spec.md]] §6
- Architecture map: [[../architecture-map.md]]
- Related ADR: [[0003-database-per-tenant]], [[0011-tenancy-is-not-part-of-the-skeleton]]
