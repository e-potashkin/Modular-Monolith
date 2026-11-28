---
id: R4
title: "Make the generated integration tests touch a real database"
layer: "tests"
deps: ["R3"]
blocks: ["R18"]
acs: ["AC-02", "AC-04"]
files_hint: ["src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/", ".template/module/content/src/Modules/ModuleName/tests/ModularMonolith.Modules.ModuleName.IntegrationTests/", "Directory.Packages.props"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings C3"
---

# R4 — Make the generated integration tests touch a real database

> Follow-up task from the review gate of 2026-11-28. Findings **C3** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** R3 · **Blocks:** R18.

## Why

`.claude/rules/testing.md` requires integration tests to run against real PostgreSQL through Testcontainers and to assert on state re-read from the database, because mapping errors and constraint violations only surface there. AC-04 names a stored row in the module's own schema.

## The finding

The generated `IntegrationTests` project references neither Testcontainers nor Respawn. Both its tests build the model from the design-time factory against a placeholder connection string and assert EF metadata. Nothing writes a row.

## Acceptance criteria

- **AC-02** — see [spec.md](../spec.md) §5.
- **AC-04** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Add Testcontainers and Respawn to the generated integration test project and to `Directory.Packages.props` if absent
- [ ] Place an order through the handler and re-read it from the module's own schema
- [ ] Reset state between tests with Respawn
- [ ] Mirror the change in the template

## Definition of Done

- [ ] A generated integration test writes a row through the handler and re-reads it from the module schema against a container; the suite is NON-red when no Docker daemon answers
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
