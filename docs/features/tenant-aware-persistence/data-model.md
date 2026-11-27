---
status: Draft
owner: "Eugene Potashkin"
updated_at: "2026-11-27"
feature_size: "L"
---

# Data model — tenant-aware-persistence

This increment adds **no new entity**. It changes one column's worth of one existing table, for a
reason that falls out of two decisions already made rather than out of anything new.

**Conventions followed**, derived from `docs/architecture-map.md` §Migrations and the accepted
decision records, corroborated by the existing migrations:

| Topic | What this repository does |
|---|---|
| Migration tool | EF Core, migrations owned by the project that owns the context |
| Table names | lower snake case — `tenants`, `outbox_messages` |
| Column names | Pascal case, the tool's default — `Id`, `IsEnabled` |
| Schemas | one per module, plus `core` for platform tables and `admin` for the registry |
| Primary keys | application-generated time-sortable identifiers for entities; the registry keys on the tenant's own identifier, which is given, not generated |
| Audit columns | none on the registry today |
| Delete strategy | none — a tenant is disabled by a flag, not deleted |
| Constraints | primary keys and indexes only; no check constraints or triggers in use |
| String types | length-bounded strings sized from the criteria |

## ER diagram

```mermaid
erDiagram
    TENANTS {
        string Id PK "the tenant's own identifier, as it arrives on a request"
        string Name "human-readable, for logs and diagnostics"
        string ConnectionString "how to reach this tenant's database. A credential"
        string Location UK "server, port and database name, normalised. Added by this increment"
        boolean IsEnabled "whether the service currently serves this tenant"
    }
    OUTBOX_MESSAGES {
        uuid Id PK "time-sortable, application-generated"
        string Type "the event's type name"
        string Payload "the serialised event"
        timestamptz OccurredOn "when the fact occurred"
        timestamptz ProcessedOn "null while pending"
        string Error "the last failure, if any"
    }
```

`TENANTS` lives once, in the `admin` database. `OUTBOX_MESSAGES` lives in the `core` schema inside
**every** tenant database. They have no relationship to draw: the registry says where a tenant's
database is, and the outbox lives inside it, so the link is a connection rather than a foreign key.
This increment does not touch `OUTBOX_MESSAGES`; it is shown because it is the other table the
shared kernel owns and a reader will otherwise wonder where it went.

## Entities

### `admin.tenants` — changed by this increment

| Column | Type | Null | Notes |
|---|---|---|---|
| `Id` | varchar(64) | no | Primary key. The tenant's own identifier, as it arrives on a request |
| `Name` | varchar(256) | no | For logs and diagnostics only |
| `ConnectionString` | varchar(1024) | no | How to reach the tenant's database. **A credential** — never logged, never returned, never used as a key in anything a human reads |
| `Location` | varchar(512) | no | **New.** The same database expressed without credentials: lowercased host, then port, then lowercased database name. Unique |
| `IsEnabled` | boolean | no | Whether the service serves this tenant. A disabled tenant is refused once the registry's staleness window has passed |

**Why `Location` exists.** Two criteria the schema does not currently meet:

1. **AC-13 is not enforced by what exists.** The criterion says a second tenant is refused when its
   stored location "resolves to the same server, port and database name" as an existing one. Today
   the unique index is on `ConnectionString` itself, so two rows differing only by username, by
   casing, or by an explicit versus implied port both insert — two tenants, one database, which is
   precisely the failure the constraint exists to prevent.
2. **§6.1 treats a connection string as a credential.** A value that must be compared, indexed and
   reported on should not be the credential itself. `Location` carries no username and no password.

Normalisation is deliberately narrow: host, port, database. It does not resolve aliases or DNS, so
two different host names pointing at one server still both insert. That limit is recorded in §11 of
the architecture document rather than hidden here — closing it needs name resolution at write time,
which the registry has no way to do reliably.

### `core.outbox_messages` — untouched

Created by the scaffold stage, inside every tenant database. This increment neither reads nor
writes it. Listed so the reader knows it was considered and left alone.

## Indexes

| Index | Table | Columns | Query it serves | Status |
|---|---|---|---|---|
| `PK_tenants` | `admin.tenants` | `Id` | Resolve one tenant by the identifier a request carries — the hot path, once per request that misses the cache | exists |
| `IX_tenants_IsEnabled` | `admin.tenants` | `IsEnabled` | List every enabled tenant — the migration pass and the per-tenant runner both walk this | exists |
| `IX_tenants_Location` | `admin.tenants` | `Location` | Not a read path. A unique index whose only job is to make AC-13 true: refuse a second tenant at a database another already uses | **added here, unique** |
| `IX_tenants_ConnectionString` | `admin.tenants` | `ConnectionString` | None. It was the previous attempt at AC-13 and enforces a weaker rule than the criterion states | **dropped here** |
| `IX_outbox_messages_ProcessedOn` | `core.outbox_messages` | `ProcessedOn` | Find unpublished messages. Belongs to the increment that adds messaging | exists, untouched |

No index is added without a query or a constraint behind it. `Location` carries one only because a
unique index is the mechanism of the criterion, not because anything reads by it.

## Test fixtures

Not migrations. Written in the form this repository already uses — container-backed integration
tests with state reset between them.

- **Two tenants, two databases.** The isolation suite creates them, migrates both, and discards
  them. Identifiers `tenant-a` and `tenant-b`; names `Tenant A (test)` and `Tenant B (test)`.
- **A tenant whose location asks for more connections than the service allows**, to assert the
  service's own figure wins (criterion Q4).
- **A disabled tenant**, to assert refusal after the staleness window.
- **A tenant whose location collides with another's**, to assert the registry refuses the write.

No fixture carries a real-looking name, address or credential. Hosts are `localhost`, users and
passwords are the container's throwaway values, and no example uses a resolvable public domain.
