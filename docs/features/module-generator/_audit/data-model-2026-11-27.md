# Data-model audit — module-generator, 2026-11-27

## Staged migrations

**None, deliberately.** This repository generates migrations with EF Core: a C# `Migration`
class, a `.Designer.cs` and a model snapshot that must agree with both. A hand-written `.sql`
pair cannot update the snapshot, so the next `dotnet ef migrations add` would diff against a stale
model and emit a corrupted migration. Staging SQL here would therefore create an artifact that is
unsafe to promote.

What `data-model.md` carries instead is the entity design, its configuration, and the DDL the tool
is expected to emit, as a review reference.

## Promote-time hint for `implement`

The migration is produced by running the command already recorded in `CLAUDE.md`:

```
dotnet ef migrations add <Name> \
  --project src/Modules/<Module>/ModularMonolith.Modules.<Module>.Infrastructure \
  --startup-project src/Host/ModularMonolith.Host \
  --context <Module>DbContext \
  --output-dir Persistence/Migrations
```

Two notes for whoever runs it. The `--startup-project` path changes in this feature: the project
is renamed `ModularMonolith.Api` while its folder keeps its name, so the path stays
`src/Host/ModularMonolith.Host` but the project file inside it is different — and `CLAUDE.md`'s
own snippet must be updated in the same change. EF Core names migrations by timestamp, so there is
no sequence number to reserve and no collision with another in-flight feature.

After generating, compare the emitted `Up` against the expected DDL in `data-model.md`. A
difference means the entity configuration does not say what the design says.

## Convention deviations

None imposed. Every choice follows what `core.outbox_messages` already does:

| Topic | Repo convention | Followed |
|---|---|:---:|
| Table naming | snake_case plural | yes |
| Column naming | PascalCase | yes |
| Primary key | `uuid`, generated in the application as version 7, `PK_<table>` | yes |
| Bounded strings | `character varying(N)` | yes |
| Timestamps | `timestamp with time zone` | yes |
| Audit columns | none present | none added |
| `CHECK` / defaults / triggers | none used | none added |

**Flagged, not changed.** Tables are snake_case while columns are PascalCase — EF Core's default
when no naming convention is configured. A generator multiplies this across every future module.
The owner chose to match the existing convention rather than introduce a second one or regenerate
the already-shipped core migration. Worth revisiting once, deliberately, rather than drifting into
it module by module.

## Drift findings

**Not applicable.** Drift is a comparison between a domain layer and its columns. `src/Modules/`
holds no module, so there is no domain layer to compare against; the entity designed here does not
exist yet in any form. The first real drift check becomes possible once the generator has produced
the Orders module.

## Breaking-change decompositions

None. Every change is additive: a new schema and a new table, in a schema no other module may
read. Nothing is altered, renamed or dropped, so no expand-backfill-contract sequence is needed.

## Open items

None carried from this stage. The `<!-- TBD -->` count is zero.

Two decisions deliberately left to the stages that own them: the example's endpoint shape belongs
to `api`, and whether the generated example survives the author's first task is a §11 open
question in `sad.md`, due before `sdd:tasks`.

## Self-check

| Check | Result |
|---|---|
| Naming matches the repository's convention | pass |
| Down reversibility — every create has its reverse | pass (stated for the schema and the table) |
| Foreign-key indexes | pass, vacuously — the model has no foreign key |
| Convention adherence, deviations flagged | pass — no deviation; one existing oddity flagged above |

ER diagram validated: one entity, three attributes, balanced, no unparsed lines.

Next stage: `api module-generator`.
