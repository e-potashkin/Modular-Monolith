---
id: T1
title: "Give the registry a credential-free location column and make it unique"
layer: "migration"
deps: []
blocks: ["T3"]
acs: ["AC-13"]
files_hint: ["docs/features/tenant-aware-persistence/migrations/", "src/SharedKernel/ModularMonolith.SharedKernel.Infrastructure/Persistence/Admin/"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---

# T1 — Give the registry a credential-free location column and make it unique

## Place in the sequence

- **Blocked by:** — · **Blocks:** T3 — per-tenant connection holder · **Wave:** 1 — nothing precedes it; the connection holder needs this column as its key.
- **Lane:** own lane, but `layer: migration` is serialized against any other migration task.

## Why (user story)

> **As an** API caller
> **I want** my request answered from my own tenant's data
> **So that** what I see is mine and nobody else's
>
> — `spec.md §4, US-02, verbatim` · full text: [spec.md](../spec.md)

Delivers the part of that story that stops two tenants being pointed at one database in the first place.

## Inlined context

> The uniqueness rule is stated over server, port and database name, while the index that exists is
> over the whole connection string. Two rows differing only by username, by casing, or by an
> explicit versus implied port both insert today — two tenants, one database.
>
> — `data-model.md §Entities, why Location exists, abridged` · full text: [data-model.md](../data-model.md)

> **Hard rule:** connection details are credentials and must never be logged or returned.
>
> — `spec.md §6.1, Personal data touched, verbatim` · full text: [spec.md](../spec.md)

> Normalisation is deliberately narrow: host, port, database. It does not resolve aliases or DNS,
> so two different host names pointing at one server still both insert.
>
> — `data-model.md §Entities, normalisation limit, verbatim` · full text: [data-model.md](../data-model.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Column | Type | Constraints | Change |
|---|---|---|---|
| `Location` | `varchar(512)` | NOT NULL, UNIQUE | added |
| `ConnectionString` | `varchar(1024)` | NOT NULL | unchanged; its unique index is dropped |

Staged pair to promote, in order:
`migrations/01_add_tenant_location.{up,down}.sql` ·
`migrations/02_backfill_tenant_location.{up,down}.sql` ·
`migrations/03_enforce_tenant_location.{up,down}.sql`

**Promotion is not a file copy.** This repository uses a tool that owns a model snapshot: add the
property, let the tool generate the migration, and carry the backfill in as raw SQL inside it.
Copying the staged `.sql` files into a migrations folder desynchronises the snapshot.

— `_audit/data-model-2026-11-27.md §Promote-time instruction, abridged` · full text: [audit](../_audit/data-model-2026-11-27.md)

## API contract

Internal — no API surface. `Location` is derived from a credential and never leaves the service.

## Acceptance criteria

### AC-13 — domain invariant

> **Given** a registry that already places one tenant at a database
> **When** anything writes a second tenant whose stored location, compared as text after lowercasing
> the host and the database name and filling in the default port, equals an existing tenant's
> **Then** the registry itself refuses the write, whoever is making it, so two tenants can never be
> made to share one database by a mistake in whatever provisions them. The comparison is textual on
> purpose: it can live in the store and therefore hold against every writer, which name resolution
> could not. Its cost is that two different host names for one server still both insert — a limit
> recorded rather than closed. This increment adds that constraint to the registry even though it
> does not otherwise write to it, because the constraint is what makes every other criterion here
> meaningful
>
> — `spec.md §5, AC-13, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Add the `Location` property to the registry record — `…Infrastructure/Persistence/Admin/TenantRecord.cs`
- [ ] Map it with a unique index, and drop the unique index on the connection string — `…/Admin/AdminDbContext.cs`
- [ ] Generate the migration with the tool so the snapshot stays in step — `…/Admin/Migrations/`
- [ ] Carry the backfill from the staged `02_*` in as raw SQL, guard included, between adding the column and creating the index
- [ ] Derive `Location` wherever a tenant is read, so nothing constructs it twice — `…/Tenancy/TenantRegistry.cs`

## Edge cases

| Case | Behaviour |
|---|---|
| A row whose connection string names no host or database | The migration aborts with a named error rather than writing an empty key under a unique index |
| Two rows that normalise to the same location | The second write is refused by the database |
| Two different host names resolving to one server | Both insert. A known limit, recorded in the data model and in `sad.md` §11 — not closed here |
| A connection string with no explicit port | Normalises to the provider default, 5432 |

## Definition of Done

- [ ] The staged pairs are promoted, and the generated migration applies and reverts cleanly
- [ ] A test registering a tenant whose location collides with an existing one fails the write
- [ ] A test proves the collision is caught when the two connection strings differ by username only
- [ ] No log line, response or error message contains a connection string
- [ ] lint + format clean
