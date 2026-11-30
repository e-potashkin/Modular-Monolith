# Tracker — orders-write-side

> Status of every task in the epic. `implement` updates **Status** and **Step** after every
> subagent it runs (and commits them with the task), so this table shows where the run is right now.
> Status: `todo` · `in_progress` · `blocked` · `review` · `done`.
> Step: `SELECT` · `RED` · `GREEN` · `REFACTOR` · `GATE` · `REVIEW` · `COMMIT` (`—` before the task starts).
> A `blocked` row carries its reason in Step, e.g. `GATE — lint red after 3 retries`.

| # | Task | Layer | Owner | Estimate | Blocked by | Status | Step |
|---|---|---|---|---|---|---|---|
| T1 | Expose tracked and untracked queryables from the shared repository | infra | Eugene Potashkin | M | — | done | COMMIT |
| T2 | Dispatch domain events from a SaveChanges interceptor | infra | Eugene Potashkin | L | — | done | COMMIT |
| T3 | Model the order aggregate, its lines and its placement event | domain | Eugene Potashkin | M | — | done | COMMIT |
| T4 | Add the lifecycle guard and the confirm and cancel moves | domain | Eugene Potashkin | S | T3 | done | COMMIT |
| T5 | Create the orders table and its unique caller reference, in the module's first migration | migration | Eugene Potashkin | M | T3 | done | COMMIT |
| T6 | Map the order lines as an owned collection and add their migration | migration | Eugene Potashkin | M | T5 | done | COMMIT |
| T7 | Validate the placement request's shape and ranges | app | Eugene Potashkin | S | T3 | done | COMMIT |
| T8 | Place an order retry-safely, with the module's error catalog | app | Eugene Potashkin | L | T1, T2, T5, T6, T7 | done | COMMIT |
| T9 | Confirm and cancel an order under the guard and the concurrency token | app | Eugene Potashkin | M | T4, T8 | done | COMMIT |
| T10 | Read one order back through a projected query | app | Eugene Potashkin | S | T8 | done | COMMIT |
| T11 | Expose the four endpoints and their wire contract | ports | Eugene Potashkin | M | T8, T9, T10 | done | COMMIT |
| T12 | Prove retry safety and lifecycle safety under concurrency | tests | Eugene Potashkin | M | T8, T9 | done | COMMIT |
| T13 | Count the database round trips an order command issues | tests | Eugene Potashkin | S | T8 | done | COMMIT |
| T14 | Measure placement and read latency, and placement throughput | tests | Eugene Potashkin | M | T11 | done | COMMIT |
| T15 | Retarget the generator's parity check away from Orders | docs | Eugene Potashkin | S | — | done | COMMIT |
| T16 | Remove every sample marker and verify none remains | docs | Eugene Potashkin | S | T11, T15 | done | COMMIT |
| T17 | Report a transition whose follow-up failed | app | Eugene Potashkin | M | T9 | done | COMMIT |
| T18 | Close the placement path's four recovery defects | app | Eugene Potashkin | L | T8 | done | COMMIT |
| T19 | Put the owed-work retry back inside the round-trip budget | app | Eugene Potashkin | S | T18 | done | COMMIT |
| T20 | Store the product identifier as sent, and reach AC-03's message | infra | Eugene Potashkin | M | T6, T7 | done | COMMIT |
| T21 | Pin the two AC-02 cases model binding owns | test | Eugene Potashkin | S | T7 | done | COMMIT |
| T22 | Correct every document the implementation outran | docs | Eugene Potashkin | L | T17, T19, T20 | done | COMMIT |
| T23 | Let the acceptance criteria catch up with the code | docs | Eugene Potashkin | S | — | done | COMMIT |
| T24 | Say once that the check-before-execute read is tracked | docs | Eugene Potashkin | S | — | done | COMMIT |
| T25 | Answer a duplicate product in one wording | app | Eugene Potashkin | S | — | done | COMMIT |
| T26 | Pin AC-02's second clause, and example the binding key shape | test | Eugene Potashkin | S | — | done | COMMIT |
| T27 | Guard the last unguarded save, and read the failure count the same way everywhere | app | Eugene Potashkin | M | — | done | COMMIT |
| T28 | Carry the four partial corrections to every site that says the same thing | docs | Eugene Potashkin | M | T27 | done | COMMIT |
| T29 | Stop the generator shipping the defect the review just fixed | infra | Eugene Potashkin | M | — | done | COMMIT |
| T30 | Correct the documents this round of fixes outran | docs | Eugene Potashkin | L | T23, T25 | done | COMMIT |
| T31 | Restore the assertion that the mark belongs to the placement path | test | Eugene Potashkin | S | — | done | COMMIT |
| T32 | Write the follow-up mark with no concurrency token | app | Eugene Potashkin | M | — | done | COMMIT |
| T33 | Make a published string the service cannot send impossible | test | Eugene Potashkin | M | — | done | COMMIT |
| T34 | Make R7 enforce what it claims | infra | Eugene Potashkin | M | — | done | COMMIT |
| T35 | Let the template teach what it says | infra | Eugene Potashkin | S | T34 | done | COMMIT |
| T36 | Make the tests pin the claims rather than the code | test | Eugene Potashkin | S | T32, T33 | done | COMMIT |
| T37 | Let AC-04b match what ships | docs | Eugene Potashkin | S | — | done | COMMIT |
| T38 | Sweep every claim by grepping the repository, not the cited file | docs | Eugene Potashkin | L | T32, T37 | done | COMMIT |

> **Added at the `review` gate, 2026-11-30.** T17–T22 are the first pass of
> `_review/review-2026-11-30.md` — the nine stage-1 findings and the ten documentation
> corrections the owner sent back to `implement`.
>
> **Added at the re-review, 2026-11-30.** T23–T31 are that record's second pass: twenty-one
> findings, all resolved Fix now. Four of the five stage-1 findings were acceptance criteria the
> earlier fixes outran, so T23 and T24 move words rather than code. The fourteen findings deferred
> at the first pass stay deferred in `spec.md` §8, each with an owner and a due stage.


> **Added at the third pass, 2026-11-30.** T32–T38 are twenty-seven findings, all resolved Fix
> now. Two of them close defect *classes* rather than instances, because the same two classes
> produced findings in all three rounds. T32 is the one that changes a design decision: the
> follow-up mark needs no concurrency token, so the bounded retry added in T27 — and the
> acceptance-criterion paragraph written to excuse its failure mode — both go.


**Total:** 38 tasks — 16 planned, 6 from the first review gate, 9 from the re-review, 7 from the third pass.
