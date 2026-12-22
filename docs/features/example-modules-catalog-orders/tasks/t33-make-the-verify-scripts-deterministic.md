---
id: T33
title: "Read script output without a pipe in the generator's verify scripts"
layer: "infra"
deps: ["T30"]
blocks: ["T34"]
acs: []
files_hint: [".template/module/verify/verify-wrapper-rollback.sh", ".template/module/verify/verify-wrapper.sh", ".template/module/verify/verify-solution-filter.sh", ".template/module/verify/verify-ci-job.sh", ".template/module/verify/verify-migration.sh", ".template/module/verify/verify-change-classifier.sh", ".template/module/verify/verify-template-engine.sh"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
---

# T33 — Read script output without a pipe in the generator's verify scripts

Follow-up to the second review of 2026-12-22: [review-2026-12-22-2.md](../_review/review-2026-12-22-2.md).

## Findings to resolve

### F32 — [stage-2] The generator's verify scripts can fail at random

- **Where:** `.template/module/verify/verify-wrapper-rollback.sh:73`, `:109-121`; the same pattern in `verify-wrapper.sh:56`, `verify-solution-filter.sh:128`, `verify-ci-job.sh:218-229`, `:253`, `verify-migration.sh:108`
- **Touches:** n/a
- **Severity:** minor. Found by the dispatcher. The line that failed is older than this feature.
- **Problem:** `printf … | grep -q` runs under `pipefail`. `grep` stops at the first match, `printf` then exits 141, and the script reports a match as missing. A loop under load gave a false miss in about 3 to 4 % of tries at 5 to 10 KB. The here-string form gave none.
- **Fix:** Use `grep -q … <<<"$OUT"` in place of the pipe.
- **Verdict:** Fix now.

## Data delta

No DB changes.

## Acceptance criteria

None. The finding touches no acceptance criterion.

## Definition of Done

- [x] No verify script pipes into grep -q, and all eight scripts pass.
- [x] the build, every test and `dotnet format ModularMonolith.slnx --verify-no-changes` are clean
