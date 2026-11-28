---
id: F3
title: "Check the migration-pass exemption and the newline name"
layer: "tests"
deps: []
blocks: []
acs: ["AC-05", "AC-10"]
files_hint: ["tests/ModularMonolith.Host.Tests/", ".template/module/verify/verify-wrapper.sh"]
owner: "Eugene Potashkin"
estimate: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-29 findings N6, N7"
---

# F3 — Check the migration-pass exemption and the newline name

> Follow-up from the re-review of 2026-11-29. Findings **N6, N7** —
> see [review-2026-11-29.md](../_review/review-2026-11-29.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** —.

## Why

Both are rules the repository states and nothing enforces.

## The finding

AC-10's second half — a host with no module started with `-- migrate` still running the pass — is tested nowhere. And the newline defect that motivated moving name validation into the shell is pinned by nothing: the invalid-name cases are empty, lower-case, hyphen and space, so reverting to a line-matching grep would pass every one.

## Acceptance criteria

- **AC-05** — see [spec.md](../spec.md) §5.
- **AC-10** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Test that the migration pass runs on a provider with no module registered
- [ ] Add a newline-bearing name, and a metacharacter name, to the wrapper's refusal cases

## Definition of Done

- [ ] Reverting either fix fails a check
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
