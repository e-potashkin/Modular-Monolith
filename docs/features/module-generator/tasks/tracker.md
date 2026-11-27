# Tracker — module-generator

> Status of every task in the epic. `implement` updates **Status** and **Step** after every
> subagent it runs (and commits them with the task), so this table shows where the run is right now.
> Status: `todo` · `in_progress` · `blocked` · `review` · `done`.
> Step: `SELECT` · `RED` · `GREEN` · `REFACTOR` · `GATE` · `REVIEW` · `COMMIT` (`—` before the task starts).
> A `blocked` row carries its reason in Step, e.g. `GATE — lint red after 3 retries`.

| # | Task | Layer | Owner | Estimate | Blocked by | Status | Step |
|---|---|---|---|---|---|---|---|
| T1 | Rename the host project and move its tests beside it | wiring | Eugene Potashkin | S | — | todo | — |
| T2 | Replace the module contract with an instance interface and a base class | wiring | Eugene Potashkin | M | T1 | todo | — |
| T3 | Discover modules from the dependency manifest | wiring | Eugene Potashkin | M | T2 | todo | — |
| T4 | Refuse to serve traffic without a module, and exempt the migration pass | wiring | Eugene Potashkin | S | T3 | todo | — |
| T5 | Add the module boundary rules and the wiring-completeness rule | tests | Eugene Potashkin | M | T2 | todo | — |
| T6 | Write the template's module skeleton — the five projects and their tests | app | Eugene Potashkin | M | T2 | todo | — |
| T7 | Write the template's example vertical slice | domain | Eugene Potashkin | M | T6 | todo | — |
| T8 | Write the template manifest and its symbols | app | Eugene Potashkin | M | T6 | todo | — |
| T9 | Write the wrapper's validation, collision check and generation | app | Eugene Potashkin | M | T8 | todo | — |
| T10 | Write the wrapper's wiring, verification and rollback | app | Eugene Potashkin | M | T9 | todo | — |
| T11 | Emit a solution filter for each generated module | app | Eugene Potashkin | S | T10 | todo | — |
| T12 | Produce the generated module's initial migration | migration | Eugene Potashkin | S | T7 | todo | — |
| T13 | Add the generate-and-build job to continuous integration | tests | Eugene Potashkin | M | T11, T12 | todo | — |
| T14 | Correct the documents this change invalidates | docs | Eugene Potashkin | S | T4 | todo | — |
| T15 | Produce the Orders module with the generator | wiring | Eugene Potashkin | M | T5, T13, T14 | todo | — |

**Total:** 15 tasks, ~14 person-days.
