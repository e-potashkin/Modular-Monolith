---
id: G2
title: "Correct the rollback of the host's build output"
layer: "app"
deps: []
blocks: ["G4"]
acs: ["AC-07"]
files_hint: [".template/module/create-module.sh"]
owner: "Eugene Potashkin"
estimate: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-30 findings S1, S3"
---

# G2 — Correct the rollback of the host's build output

> Follow-up from the third review, 2026-11-30. Findings **S1, S3** —
> see [review-2026-11-30.md](../_review/review-2026-11-30.md).

## Why

Exit code 5 exists so a caller can tell a restored checkout from one that needs a hand. A branch that claims success after failing defeats it.

## The finding

The host-obj removal swallows its failure with no read-back, unlike the two branches beside it, and the restore then copies the backup into the surviving directory and succeeds — so the run exits 4 saying everything was undone. Separately the rollback restores obj and leaves bin, whose dependency manifest still names the deleted module, and the restored project file keeps its original timestamp so the next build can skip the rebuild.

## Acceptance criteria

- **AC-07** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Read back after removing the host's build output, and restore only when that succeeded
- [ ] Remove the host's bin as well as its obj
- [ ] Make sure the next build cannot consider the host up to date

## Definition of Done

- [ ] A failed removal reports exit 5; no stale manifest names the rolled-back module
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
