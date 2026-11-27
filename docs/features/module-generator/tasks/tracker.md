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

**Total:** 14 tasks, ~13 person-days.
