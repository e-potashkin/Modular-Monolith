---
id: H1
title: "Fix the five findings of the fourth review"
layer: "app"
deps: []
blocks: []
acs: ["AC-07", "AC-08", "AC-09", "AC-16", "AC-17"]
files_hint: [".template/module/create-module.sh", ".template/module/verify/verify-wrapper-rollback.sh", "docs/features/module-generator/spec.md", ".github/workflows/ci.yml"]
owner: "Eugene Potashkin"
estimate: "S"
status: "done"
step: "COMMIT"
source: "review-2026-12-01 findings P1-P5"
---

# H1 — Fix the five findings of the fourth review

> From [review-2026-12-01.md](../_review/review-2026-12-01.md). One task rather than five,
> because the findings are small and land together.

- **P1** the rollback destroyed the host's `bin` without having recorded it.
- **P2** spec §6 still described the pre-G3 elapsed measure.
- **P3** the timeout did not bound the target, and its rationale was arithmetically false.
- **P4** a dead `using` in both copies.
- **P5** the exit-5 case failed rather than skipping as root, and named an inert seam.

## Definition of Done

- [x] A pre-existing host `bin` survives every failure path, asserted on all four seams
- [x] §6 says what the elapsed figure contains, with the measurement that settles the target
- [x] The timeout bounds the five-minute target, and the check asserts both ends
- [x] unit gate green, lint + vet clean
- [x] the template and the Orders module stay in step (AC-17)
