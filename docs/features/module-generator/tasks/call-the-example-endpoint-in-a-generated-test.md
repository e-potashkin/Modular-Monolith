---
id: R3
title: "Call the generated module's example operation in a generated test"
layer: "tests"
deps: ["R1"]
blocks: ["R4", "R5", "R18"]
acs: ["AC-02", "AC-12"]
files_hint: ["src/Modules/Orders/tests/ModularMonolith.Modules.Orders.ApiTests/", ".template/module/content/src/Modules/ModuleName/tests/ModularMonolith.Modules.ModuleName.ApiTests/"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "S"
status: "done"
step: "COMMIT"
source: "review-2026-11-28 findings S1"
---

# R3 — Call the generated module's example operation in a generated test

> Follow-up task from the review gate of 2026-11-28. Findings **S1** —
> see [review-2026-11-28.md](../_review/review-2026-11-28.md).

## Place in the sequence

- **Blocked by:** R1 · **Blocks:** R4, R5, R18.

## Why

AC-02 and AC-12 both name an outcome only an HTTP call can show. Today no test anywhere calls the endpoint; the API tests reflect over attributes.

## The finding

AC-12's supersession note records the exact failure this would have caught: an inherited `[Authorize]` made the endpoint answer 500, not 401, because no scheme is registered. A reflection test over `AllowAnonymousAttribute` cannot see that.

## Acceptance criteria

- **AC-02** — see [spec.md](../spec.md) §5.
- **AC-12** — see [spec.md](../spec.md) §5.

## Checklist

- [ ] Build the test host inside the module's own test project, registering only this module — the real host stays out, so the solution filter still excludes it (AC-14)
- [ ] Test one: no authentication scheme registered, POST the example request, assert the operation answers (AC-12)
- [ ] Test two: an authentication scheme supplied by the test, POST as an authenticated caller, assert the answer (AC-02)
- [ ] Assert the failure path too: a blank request answers 400 with `ValidationProblemDetails`
- [ ] Mirror every test in the template

## Definition of Done

- [ ] A test posts to the example route and asserts the response, with no scheme and with one; removing `[AllowAnonymous]` makes the first test fail
- [ ] unit gate green, lint + vet clean
- [ ] the template and the Orders module stay in step (AC-17)
