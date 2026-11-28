---
id: F1
title: "Prove AC-02 end to end in one test"
layer: "tests"
deps: ["F6"]
blocks: []
acs: ["AC-02"]
files_hint: ["src/Modules/Orders/tests/ModularMonolith.Modules.Orders.IntegrationTests/", ".template/module/content/src/Modules/ModuleName/tests/"]
owner: "Eugene Potashkin"
estimate: "M"
status: "done"
step: "COMMIT"
source: "review-2026-11-29 findings N1"
---

# F1 — Prove AC-02 end to end in one test

> Follow-up from the re-review of 2026-11-29. Findings **N1** —
> see [review-2026-11-29.md](../_review/review-2026-11-29.md).

## Place in the sequence

- **Blocked by:** F6 · **Blocks:** —.

## Why

AC-02 names one test that calls the operation as an authenticated caller AND has its migrations applied. sad.md Flow 4 draws exactly that.

## The finding

The authenticated HTTP test runs against substituted persistence, so no migration has been applied in it. The real-database test calls the handler directly and never goes over HTTP. Both halves are proven, never together.

## Acceptance criteria

- **AC-02** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Start the module's in-memory host against the container, with the module's real services
- [ ] POST the example route as an authenticated caller
- [ ] Re-read the row from the module's own schema and assert the identifier the response carried
- [ ] Mirror in the template

## Definition of Done

- [ ] One test posts over HTTP and re-reads the stored row from the migrated schema
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
