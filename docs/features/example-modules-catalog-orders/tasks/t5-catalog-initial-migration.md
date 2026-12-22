---
id: T5
title: "Create the Catalog module's initial migration"
layer: "migration"
deps: ["T4"]
blocks: ["T6", "T7", "T8"]
acs: ["AC-19"]
files_hint: ["docs/features/example-modules-catalog-orders/migrations/01_create_products.up.sql", "docs/features/example-modules-catalog-orders/migrations/01_create_products.down.sql", "src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/Migrations", "src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T5 — Create the Catalog module's initial migration

## Place in the sequence

- **Blocked by:** T4 — Scaffold the Catalog module and model the Product aggregate · **Blocks:** T6 — Add a product through a flat handler and an open endpoint · T7 — Read one product and list products by page number with a total · T8 — Publish the Catalog contracts and answer one verdict per product · **Wave:** 3 — after T4 maps the aggregate.
- **Lane:** migration lane, serialized. T6, T7, T8 and T9 share `Catalog.IntegrationTests` and run after it.

## Why (user story)

> **As an** operator
> **I want** the migration pass to prepare the Catalog and the Orders schemas
> **So that** the service starts against a database that matches both modules
>
> — `spec.md §4, US-10, verbatim` · full text: [spec.md](../spec.md)

This task makes the migration pass prepare the Catalog schema with its own migration history.

## Inlined context

> **Hard rule:** The staged `.up.sql` and `.down.sql` files under `./migrations/` are a design
> artifact. They state the DDL that each generated migration must produce. `implement` does not copy
> them into a migrations folder. It writes the entity configurations, runs `dotnet ef migrations add`,
> and compares the generated migration with these files.
>
> — `data-model.md, header note, abridged` · full text: [data-model.md](../data-model.md)

> Run the migration pass on an empty database: prepare the platform tables in the platform schema;
> then the Catalog tables and the Catalog migration history, both in the Catalog schema; then the
> Orders tables and the Orders migration history, both in the Orders schema. Postcondition: three
> schemas, each with its own migration history. Reverting is not an operator step: a migration test
> checks it (QS-7).
>
> — `sad.md §6, «Run the migration pass», abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** Migration reversibility: 0 failures over 1 apply-and-revert cycle against a real
> server — each module's own migration test in its integration suite, applying and reverting the
> tracked migrations (the Orders one exists today and is rewritten; the Catalog one is built here).
>
> — `spec.md §6, row «Migration reversibility», abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Column | Type | Constraints | Change |
|---|---|---|---|
| `Id` | `uuid` | PK, app-generated (GUID v7) | added |
| `Name` | `character varying(200)` | NOT NULL, not unique | added |
| `Price` | `numeric` | NOT NULL, no precision, no scale | added |
| `Status` | `integer` | NOT NULL; `0` active, `1` discontinued | added |

— `data-model.md §Entities, table catalog.products, abridged` · full text: [data-model.md](../data-model.md)

Index `IX_products_Name_Id` on (`Name`, `Id`), not unique. No UNIQUE, no FK, no DEFAULT, no CHECK.

Staged pair (design artifact, compare only): `docs/features/example-modules-catalog-orders/migrations/01_create_products.up.sql` / `01_create_products.down.sql`.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-19 — both schemas travel with their modules

> **Given** an empty database
> **When** the operator runs the migration pass
> **Then** the platform's tables are prepared first, then the Catalog's and the Orders module's
> tables each in the module's own schema with its own migration history. Reverting is not the
> operator's step and this feature gives the operator no procedure for it: a skeleton maintainer
> checks that reverting a module's migrations removes that module's own tables, while the module's
> schema and its migration history may remain
>
> — `spec.md §5, AC-19, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [x] Run `dotnet ef migrations add InitialCreate --project src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure --startup-project src/Host/ModularMonolith.Host --context CatalogDbContext --output-dir Persistence/Migrations`
- [x] Compare the generated `Up` and `Down` with the staged pair. Correct `ProductConfiguration` when they differ; do not hand-edit the migration — `src/Modules/Catalog/ModularMonolith.Modules.Catalog.Infrastructure/Persistence/`
- [x] Switch the integration fixture from model-built schema to the migration, and enable the history-table test that skipped itself — `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/`
- [x] Add the migration test: apply, assert the table and the index, revert, assert the table is gone — `src/Modules/Catalog/tests/ModularMonolith.Modules.Catalog.IntegrationTests/`

## Edge cases

| Case | Behaviour |
|---|---|
| Revert | `catalog.products` is dropped; the `catalog` schema and its `__EFMigrationsHistory` may remain (AC-19) |
| `Price` generated with a precision | Wrong: the staged DDL says `numeric` with no precision and no scale |
| A unique index on `Name` | Wrong: AC-01 accepts a name that another product carries |
| The history table lands in `public` | Wrong: it must be `catalog.__EFMigrationsHistory` |

## Definition of Done

- [x] the generated migration matches the staged pair column by column and index by index
- [x] the migration test applies and reverts with 0 failures against a Testcontainers server
- [x] a test asserts `catalog.__EFMigrationsHistory` exists after the apply
- [x] `dotnet run --project src/Host/ModularMonolith.Host -- migrate` exits 0 on an empty database
- [x] every Hard Rule inlined above still holds
- [x] `dotnet build ModularMonolith.slnx` and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
