---
id: R15
title: "Restore the repository's own style rules and narrow the test suppression list"
layer: "app"
deps: []
blocks: ["R18"]
acs: []
files_hint: [".editorconfig", "Directory.Build.props", ".claude/rules/testing.md"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings C8, C9"
---

# R15 — Restore the repository's own style rules and narrow the test suppression list

> Follow-up task from the review gate of 2026-11-28. Findings **C8, C9** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** — · **Blocks:** R18.

## Why

Style is enforced by the build. A generic editor dump quietly turns that enforcement off.

## The finding

`.editorconfig` grew from 65 to 440 lines and lost the rules this repository chose: file-scoped namespaces are now enforced by nothing, braces and accessibility modifiers dropped to silent, every naming rule dropped to suggestion, and the two-space and Markdown sections were dropped although every such file in the tree is two-space. Separately, the test-project `NoWarn` list silences three multi-line layout rules its own stated reason does not cover.

## Acceptance criteria

No acceptance criterion: a quality finding from the 2026-11-28 review.

## Checklist

- [ ] Restore the rules the repository had, keeping only the additions this change needs
- [ ] Restore the two-space section and the Markdown section
- [ ] Drop the three layout rules from the test suppression list, or extend the comment and the testing rules file to say why test code needs them off

## Definition of Done

- [ ] File-scoped namespaces are enforced again, the suppression list matches its stated reason, and `dotnet format --verify-no-changes` is clean
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
