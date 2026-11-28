---
id: R9
title: "Harden the generator: name check, collisions, interrupt, reserved names, exit codes"
layer: "app"
deps: []
blocks: ["R11", "R12", "R14", "R18"]
acs: ["AC-05", "AC-07", "AC-08"]
files_hint: [".template/module/create-module.sh", ".template/module/verify/verify-wrapper.sh", "docs/features/module-generator/contracts/cli.md"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings G2, G3, G4, G7, G13"
---

# R9 — Harden the generator: name check, collisions, interrupt, reserved names, exit codes

> Follow-up task from the review gate of 2026-11-28. Findings **G2, G3, G4, G7, G13** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** R11, R12, R14, R18.

## Why

US-03 promises the author is stopped before a half-made module exists. Five holes break that promise.

## The finding

The name regex is matched per line by `grep`, so a name containing a newline passes and then splits the collision and read-back patterns in two — a wiring verification can pass without the wiring. The case-only collision rule is checked against folders only, while the solution and host greps are case-sensitive. There is no `trap`, so an interrupt during generation leaves a half-made module and an orphaned backup. The reserved-name list fails open when `Schemas.cs` moves. An unguarded `find` in the report can make a successful run exit non-zero, and a failed rollback exits 4, the same code the CLI contract gives a restored checkout.

## Acceptance criteria

- **AC-05** — see [spec.md](../spec.md) §5.
- **AC-07** — see [spec.md](../spec.md) §5.
- **AC-08** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Validate the whole name string in the shell, not per line
- [ ] Make the solution and host collision greps case-insensitive, and extend the case-only rule to both sites
- [ ] Install a trap on INT, TERM and ERR that rolls back, and clear it before the report
- [ ] Fail closed when the reserved-name source cannot be read or yields nothing; quote the loop over it
- [ ] Guard the report's directory listings; give a failed rollback its own exit code and record it in the CLI contract

## Definition of Done

- [ ] `verify-wrapper.sh` covers a newline-bearing name, a case-only collision in the solution and in the host, and a missing reserved-name source; an interrupted run leaves the tree as it was
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
