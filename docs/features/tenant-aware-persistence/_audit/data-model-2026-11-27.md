# Data-model audit — tenant-aware-persistence — 2026-11-27

## Staged migrations — NOT in the live tree

These are staged under `docs/features/tenant-aware-persistence/migrations/`. Nothing was written
into any module's migrations folder. `implement` promotes them when the code that needs them is
actually being written.

| Ordinal | Files | What it does |
|---|---|---|
| 01 | `01_add_tenant_location.{up,down}.sql` | Adds `Location`, nullable. Expand |
| 02 | `02_backfill_tenant_location.{up,down}.sql` | Derives `Location` from each row's connection string, and refuses to continue if any row yields no host or database. Backfill |
| 03 | `03_enforce_tenant_location.{up,down}.sql` | Makes `Location` required and unique; drops the weaker index on the raw connection string. Contract |

## Promote-time instruction — read before promoting

This repository uses EF Core migrations, which own a model snapshot. **Do not copy this SQL into a
migrations folder.** Promotion means:

1. Add a `Location` property to the registry's record type and map it with a unique index.
2. Generate the migration with the tool, so the snapshot stays in step.
3. Put the backfill from `02` into that migration as raw SQL between the column being added and the
   index being created — the tool cannot generate a backfill.
4. Keep the guard. A malformed row under a unique index is worse than a failed migration.

Hand-written SQL files in the migrations folder would desynchronise the snapshot, and the next
generated migration would try to add the column again.

## Verification actually performed

Run against a scratch database on the local server, created and dropped for the purpose:

| Check | Result |
|---|---|
| 01 → 02 → 03 apply cleanly | pass |
| Backfill normalises correctly | `Host=DB1;Port=55432;Database=Tenant_Acme` became `db1:55432/tenant_acme`; a row with no port defaulted to 5432 |
| The constraint refuses what AC-13 describes | a second tenant at the same database, differing only by username, was rejected with a unique-violation. Under the index this replaces, that row would have been accepted |
| 03 → 02 → 01 roll back cleanly | pass — the table returned to exactly four columns and its two original indexes |
| The guard fires on a malformed row | pass — a connection string with no host or database aborted the backfill with a named error rather than writing an empty key |

## Self-check — 4 mandatory

| Check | Result |
|---|---|
| Naming matches the repository's convention | pass — lower snake-case table, quoted Pascal-case columns, `IX_` index prefix, matching the existing migration |
| Down reversibility | pass — every statement has its inverse, verified by applying and rolling back |
| An index on every foreign key | not applicable — this change introduces no foreign key. The registry has none by design: a tenant's database is reached by connecting, not by a reference |
| Convention adherence | pass, with one deliberate divergence below |

**Divergence flagged.** `02` uses a procedural block to raise an error. Nothing else in this
repository uses procedural SQL. It is here because a silent partial backfill would place an empty
or half-formed value under a unique index, which is the one outcome worse than the migration
failing. If the reviewer prefers, the same guard can live in the promoting code instead; what it
must not do is disappear.

## Drift

| Finding | Status |
|---|---|
| The registry's record type has no `Location` property, while the staged migration adds the column | **Expected.** The staged schema is deliberately ahead of the model; promotion closes it by step 1 above. Recorded so it is not mistaken for an oversight |

No other drift. No column exists without a field, and no field without a column.

## Limits recorded, not solved

- Normalisation covers host, port and database name only. Two different host names resolving to one
  server still both insert. Closing that needs name resolution at write time, which the registry
  cannot do reliably. Recorded in the architecture document's risks rather than hidden here.
- The connection string remains stored in plain text. §6.1 requires it never be logged or returned,
  which this change supports by giving every comparison and index a credential-free column to use
  instead. Encryption at rest was not in scope and is not addressed.

## Open items

No `<!-- TBD -->` remains in `data-model.md`.
