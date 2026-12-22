---
id: T36
title: "Read the host file without a pipe in the generator"
layer: "infra"
deps: []
blocks: []
acs: []
files_hint: [".template/module/create-module.sh"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T36 — Read the host file without a pipe in the generator

Follow-up to the third review of 2026-12-22: [review-2026-12-22-3.md](../_review/review-2026-12-22-3.md).

## Findings to resolve

### F35 — [stage-2] The generator still has the pipe defect that F32 removed from the verify scripts

- **Where:** `.template/module/create-module.sh:115`, `:229-230`
- **Touches:** n/a
- **Severity:** minor. Confirmed by the reviewer on the extracted command, not on a full generator run. Older than this feature.
- **Problem:** `grep … | grep -Eq …` runs under `pipefail`, so the collision check can read a match as "no collision". On Linux it missed 74 of 300 tries with 6 modules in the host file, and none with 3 to 5. The repository has 2. The folder, filter, contract and solution checks run first, so only a reference left in the host file alone gets through.
- **Fix:** Use one `grep -Eq` over the host file in both places. The single form missed 0 of 400 tries.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

None. The finding touches no acceptance criterion.

## Definition of Done

- [x] create-module.sh pipes nothing into grep -q, still refuses a module that only the host file names, and all eight verify scripts pass.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
