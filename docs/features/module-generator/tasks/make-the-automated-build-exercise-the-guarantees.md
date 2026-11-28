---
id: R14
title: "Make the automated build run the verification scripts and build the host"
layer: "tests"
deps: ["R9", "R10", "R11", "R12", "R13"]
blocks: ["R18"]
acs: ["AC-09"]
files_hint: [".github/workflows/ci.yml", ".template/module/ci-generate-and-build.sh", ".template/module/verify/verify-ci-job.sh"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings G1, G5, G10"
---

# R14 — Make the automated build run the verification scripts and build the host

> Follow-up task from the review gate of 2026-11-28. Findings **G1, G5, G10** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** R9, R10, R11, R12, R13 · **Blocks:** R18.

## Why

A rule nothing checks is a rule that erodes. Seven verification scripts are checked in and none of them runs.

## The finding

Continuous integration runs one generator step. Validation, collision, rollback and filter behaviour can all regress silently. The generate-and-build job also builds the module's solution filter, which excludes the host by design, so a host that no longer compiles with the module, or a module the host cannot discover, passes the job. The job skips the format check the spec's §6 table claims it makes.

## Acceptance criteria

- **AC-09** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Run the scripts that need no Docker in the generate-and-build job
- [ ] Run `verify-migration.sh` in the job that already has a Docker daemon
- [ ] Build the whole solution, not only the module's filter, so the host compiles with the generated module
- [ ] Assert the host discovers the generated module
- [ ] Check formatting for the generated module

## Definition of Done

- [ ] Every verification script runs in the automated build; the job fails when the host cannot compile with the generated module, when discovery misses it, or when its formatting differs
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
