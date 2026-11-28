# Tracker — module-generator

> Status of every task in the epic. `implement` updates **Status** and **Step** after every
> subagent it runs (and commits them with the task), so this table shows where the run is right now.
> Status: `todo` · `in_progress` · `blocked` · `review` · `done`.
> Step: `SELECT` · `RED` · `GREEN` · `REFACTOR` · `GATE` · `REVIEW` · `COMMIT` (`—` before the task starts).
> A `blocked` row carries its reason in Step, e.g. `GATE — lint red after 3 retries`.

| # | Task | Layer | Owner | Estimate | Blocked by | Status | Step |
|---|---|---|---|---|---|---|---|
| T1 | Replace the module contract with an instance interface and a base class | wiring | Eugene Potashkin | M | — | done | COMMIT |
| T2 | Discover modules from the dependency manifest | wiring | Eugene Potashkin | M | T1 | done | COMMIT |
| T3 | Refuse to serve traffic without a module, and exempt the migration pass | wiring | Eugene Potashkin | S | T2 | done | COMMIT |
| T4 | Add the module boundary rules and the wiring-completeness rule | tests | Eugene Potashkin | M | T1 | done | COMMIT |
| T5 | Write the template's module skeleton — the five projects and their tests | app | Eugene Potashkin | M | T1 | done | COMMIT |
| T6 | Write the template's example vertical slice | domain | Eugene Potashkin | M | T5 | done | COMMIT |
| T7 | Write the template manifest and its symbols | app | Eugene Potashkin | M | T5 | done | COMMIT |
| T8 | Write the wrapper's validation, collision check and generation | app | Eugene Potashkin | M | T7 | done | COMMIT |
| T9 | Write the wrapper's wiring, verification and rollback | app | Eugene Potashkin | M | T8 | done | COMMIT |
| T10 | Emit a solution filter for each generated module | app | Eugene Potashkin | S | T9 | done | COMMIT |
| T11 | Produce the generated module's initial migration | migration | Eugene Potashkin | S | T6 | done | COMMIT |
| T12 | Add the generate-and-build job to continuous integration | tests | Eugene Potashkin | M | T10, T11 | done | COMMIT |
| T13 | Correct the documents this change invalidates | docs | Eugene Potashkin | S | T3 | done | COMMIT |
| T14 | Produce the Orders module with the generator | wiring | Eugene Potashkin | M | T4, T12, T13 | done | COMMIT |
| R1 | Stop the module re-registering the mediator and the validators | wiring | Eugene Potashkin | S | — | done | COMMIT |
| R2 | Refuse a duplicate module name or schema, and name the assembly on a load failure | wiring | Eugene Potashkin | S | — | done | COMMIT |
| R3 | Call the generated module's example operation in a generated test | tests | Eugene Potashkin | M | R1 | done | COMMIT |
| R4 | Make the generated integration tests touch a real database | tests | Eugene Potashkin | M | R3 | done | COMMIT |
| R5 | Replace the two tautological tests in the generated module | tests | Eugene Potashkin | S | R3 | done | COMMIT |
| R6 | Settle what the sample's domain event does | domain | Eugene Potashkin | S | — | done | COMMIT |
| R7 | Make the module-isolation rule read project references, not compiled ones | tests | Eugene Potashkin | S | — | done | COMMIT |
| R8 | Test the feature gate, the logging behaviour and the flag source | tests | Eugene Potashkin | S | — | done | COMMIT |
| R9 | Harden the generator: name check, collisions, interrupt, reserved names, exit codes | app | Eugene Potashkin | M | — | done | COMMIT |
| R10 | Make blank-modules.sh refuse the tracked tree | app | Eugene Potashkin | S | — | done | COMMIT |
| R11 | Emit the module's initial migration as part of generation | migration | Eugene Potashkin | M | R9 | done | COMMIT |
| R12 | Close the rollback seams: the untested filter path and the assertion that cannot fail | tests | Eugene Potashkin | S | R9 | done | COMMIT |
| R13 | Exercise AC-13's multi-module premise against a database | tests | Eugene Potashkin | S | R11 | done | COMMIT |
| R14 | Make the automated build run the verification scripts and build the host | tests | Eugene Potashkin | M | R9, R10, R11, R12, R13 | done | COMMIT |
| R15 | Restore the repository's own style rules and narrow the test suppression list | app | Eugene Potashkin | S | — | done | COMMIT |
| R16 | Correct the image build inputs | app | Eugene Potashkin | S | — | done | COMMIT |
| R17 | Correct the five documents that still describe a replaced contract | docs | Eugene Potashkin | S | R6, R7, R11 | done | COMMIT |
| R18 | Reprove that the Orders module is still generator output | wiring | Eugene Potashkin | S | R1, R2, R3, R4, R5, R6, R7, R8, R9, R10, R11, R12, R13, R14, R15, R16, R17 | done | COMMIT |

**Total:** 14 tasks, ~13 person-days.

## Review follow-up — 2026-11-28

The rows R1–R18 above carry the 30 fix-now findings of
[review-2026-11-28.md](../_review/review-2026-11-28.md). The gate verdict was CHANGES REQUESTED;
it clears when every R row reaches `done` and the changed surface is re-reviewed.

**Original total:** 14 tasks, ~13 person-days.

## Re-review follow-up — 2026-11-29

| # | Task | Layer | Owner | Estimate | Blocked by | Status | Step |
|---|---|---|---|---|---|---|---|
| F1 | Prove AC-02 end to end in one test | tests | Eugene Potashkin | M | F6 | done | COMMIT |
| F2 | Correct the remaining contract documents and the elapsed-time measure | docs | Eugene Potashkin | S | F5 | done | COMMIT |
| F3 | Check the migration-pass exemption and the newline name | tests | Eugene Potashkin | S | — | done | COMMIT |
| F4 | Make the two weak guards bite | tests | Eugene Potashkin | S | — | done | COMMIT |
| F5 | Make the rollback trap honest, and the seam exercise a real failure | app | Eugene Potashkin | M | — | done | COMMIT |
| F6 | Make the database suite robust | tests | Eugene Potashkin | M | — | done | COMMIT |
| F7 | Correct the smaller C# defects | app | Eugene Potashkin | S | — | done | COMMIT |
| F8 | Tidy the remainder and say the sample is not idempotent | app | Eugene Potashkin | S | — | done | COMMIT |

The rows F1–F8 carry 23 of the 24 findings of
[review-2026-11-29.md](../_review/review-2026-11-29.md); N2 was resolved by withdrawing
`contracts/openapi.yaml`. The gate clears when every F row reaches `done` and the changed surface
is reviewed again.

## Third-review follow-up — 2026-11-30

| # | Task | Layer | Owner | Estimate | Blocked by | Status | Step |
|---|---|---|---|---|---|---|---|
| G1 | Compose the end-to-end test the way the host composes | tests | Eugene Potashkin | S | — | done | COMMIT |
| G2 | Correct the rollback of the host's build output | app | Eugene Potashkin | S | — | done | COMMIT |
| G3 | Close the remaining Docker hole and correct the elapsed figure | tests | Eugene Potashkin | S | — | done | COMMIT |
| G4 | Assert the three paths nothing proves | tests | Eugene Potashkin | M | G2 | done | COMMIT |
| G5 | Correct the documents and bound the job again | docs | Eugene Potashkin | S | G3 | done | COMMIT |

The rows G1–G5 carry the 13 findings of
[review-2026-11-30.md](../_review/review-2026-11-30.md). Three of them are defects in the F-task
fixes, so this round reviews the fixes rather than the findings.

## Fourth-review follow-up — 2026-12-01

| # | Task | Layer | Owner | Estimate | Blocked by | Status | Step |
|---|---|---|---|---|---|---|---|
| H1 | Fix the five findings of the fourth review | app | Eugene Potashkin | S | — | done | COMMIT |

