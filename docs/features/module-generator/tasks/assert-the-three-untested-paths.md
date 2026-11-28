---
id: G4
title: "Assert the three paths nothing proves"
layer: "tests"
deps: ["G2"]
blocks: []
acs: ["AC-07", "AC-10"]
files_hint: [".template/module/verify/verify-wrapper-rollback.sh", "tests/ModularMonolith.Host.Tests/MigrationStartModeTests.cs"]
owner: "Eugene Potashkin"
estimate: "M"
status: "done"
step: "COMMIT"
source: "review-2026-11-30 findings T4, S2, S7"
---

# G4 — Assert the three paths nothing proves

> Follow-up from the third review, 2026-11-30. Findings **T4, S2, S7** —
> see [review-2026-11-30.md](../_review/review-2026-11-30.md).

## Why

A contract nothing checks erodes, which is the finding this feature has now collected three times.

## The finding

Exit code 5 is documented and asserted by nothing, while the sync report claims the scripts assert the CLI's exit codes. The host build-output restore branch never runs, because the verification script prunes every bin and obj from its base copy. And the migration-exemption test passes even if the two lines in Program.cs that implement the exemption are swapped.

## Acceptance criteria

- **AC-07** — see [spec.md](../spec.md) §5.
- **AC-10** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Make a rollback fail its restore and assert exit 5 and the named paths
- [ ] Pre-create the host's build output so the restore branch runs, and assert it came back
- [ ] Drive the exemption through the host's own start path, so reordering it fails

## Definition of Done

- [ ] Each of the three paths fails a check when broken
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
