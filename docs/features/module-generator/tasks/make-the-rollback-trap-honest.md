---
id: F5
title: "Make the rollback trap honest, and the seam exercise a real failure"
layer: "app"
deps: []
blocks: ["F2"]
acs: ["AC-07"]
files_hint: [".template/module/create-module.sh", ".template/module/verify/verify-wrapper-rollback.sh", ".template/module/ci-generate-and-build.sh"]
owner: "Eugene Potashkin"
estimate: "M"
status: "done"
step: "COMMIT"
source: "review-2026-11-29 findings N8, N9, N10, N11"
---

# F5 — Make the rollback trap honest, and the seam exercise a real failure

> Follow-up from the re-review of 2026-11-29. Findings **N8, N9, N10, N11** —
> see [review-2026-11-29.md](../_review/review-2026-11-29.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** F2.

## Why

AC-07 requires the checkout to be as it was. The trap that promises it is dead code for the failures it was written for.

## The finding

set -E is missing, so the ERR arm cannot fire for a failure inside a function — and every step runs inside one; verified on bash 5.3. rollback does not disarm the trap that invoked it and deletes the backup before exiting, so a second interrupt re-enters it, the restore fails and the script exits 5 on a checkout that is already whole. The migration seam returns before anything is built, so the one exit-4-after-migration test proves the rollback of a step that wrote nothing. And `rsync --exclude .git/` matches directories only, so a worktree's .git file is copied and the new guard refuses a legitimate scratch copy.

## Acceptance criteria

- **AC-07** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Disarm the trap as rollback's first statement, then add set -E
- [ ] Move the migration seam so it fails after the build, not before
- [ ] Say in cli.md what restored covers, or remove the host's regenerated build output too
- [ ] Use `--exclude .git` without the trailing slash in both rsync calls

## Definition of Done

- [ ] A failure inside a function rolls back; a second interrupt during rollback does not report a broken checkout; the migration seam fails after a build
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
