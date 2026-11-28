---
id: G5
title: "Correct the documents and bound the job again"
layer: "docs"
deps: ["G3"]
blocks: []
acs: ["AC-09", "AC-16"]
files_hint: ["docs/features/module-generator/sad.md", ".template/module/.template.config/template.json", ".github/workflows/ci.yml", ".template/module/verify/verify-ci-job.sh"]
owner: "Eugene Potashkin"
estimate: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-30 findings T1, T3, T5, S6"
---

# G5 — Correct the documents and bound the job again

> Follow-up from the third review, 2026-11-30. Findings **T1, T3, T5, S6** —
> see [review-2026-11-30.md](../_review/review-2026-11-30.md).

## Why

AC-16 forbids a document describing what was replaced, and removing a flaky bound left no bound at all.

## The finding

sad.md still budgets the job at three minutes in the Flow 3 note and in quality goal QG-2, after §6 moved it to five, and the workflow check still says the same. sad.md also still records as accepted debt that the architecture map describes a registration contract never built, which R17 corrected. One dead template exclude survived the tidy. And the only duration check left is a floor quoting the obsolete figure, against a job declaring a twenty-minute timeout.

## Acceptance criteria

- **AC-09** — see [spec.md](../spec.md) §5.
- **AC-16** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Raise the Flow 3 note and QG-2 to five minutes with the reason §6 carries
- [ ] Rewrite the accepted-debt rows that describe the corrected map
- [ ] Delete the dead exclude
- [ ] Bound the job where it is enforced — a timeout matching the target — and assert the ceiling

## Definition of Done

- [ ] No document carries the superseded figure, and a job that doubles in duration fails
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
