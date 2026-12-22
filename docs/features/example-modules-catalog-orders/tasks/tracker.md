# Tracker — example-modules-catalog-orders

> Status of every task in the epic. `implement` updates **Status** and **Step** after every
> subagent it runs (and commits them with the task), so this table shows where the run is right now.
> Status: `todo` · `in_progress` · `blocked` · `review` · `done`.
> Step: `SELECT` · `RED` · `GREEN` · `REFACTOR` · `GATE` · `REVIEW` · `COMMIT` (`—` before the task starts).
> A `blocked` row carries its reason in Step, e.g. `GATE — lint red after 3 retries`.

| # | Task | Layer | Owner | Estimate | Blocked by | Status | Step |
|---|---|---|---|---|---|---|---|
| T1 | Deliver module events through an in-memory event bus with a hosted reader | infra | Eugene Potashkin | M | — | done | COMMIT |
| T2 | Answer every unhandled exception with one fixed 500 body | ports | Eugene Potashkin | M | — | done | COMMIT |
| T3 | Stop domain-event dispatch at the first failure and delete the follow-up machinery from the kernel | infra | Eugene Potashkin | L | — | done | COMMIT |
| T4 | Scaffold the Catalog module and model the Product aggregate | domain | Eugene Potashkin | L | T3 | done | COMMIT |
| T5 | Create the Catalog module's initial migration | migration | Eugene Potashkin | S | T4 | done | COMMIT |
| T6 | Add a product through a flat handler and an open endpoint | app | Eugene Potashkin | M | T5 | done | COMMIT |
| T7 | Read one product and list products by page number with a total | app | Eugene Potashkin | M | T5 | done | COMMIT |
| T8 | Publish the Catalog contracts and answer one verdict per product | app | Eugene Potashkin | M | T5 | done | COMMIT |
| T9 | Discontinue a product and publish the module event from a domain-event handler | app | Eugene Potashkin | M | T1, T2, T6, T8 | done | COMMIT |
| T10 | Remove the caller reference, the follow-up mark and the concurrency token from Orders | domain | Eugene Potashkin | L | T3 | done | COMMIT |
| T11 | Return the refusal reason from Order.Confirm and Order.Cancel | domain | Eugene Potashkin | M | T10 | done | COMMIT |
| T12 | Place an order through the Catalog's service contract with a price snapshot on each line | app | Eugene Potashkin | L | T8, T11 | done | COMMIT |
| T13 | Cancel the open orders for a discontinued product in one save | app | Eugene Potashkin | M | T1, T12 | done | COMMIT |
| T14 | Forbid cycles among module contract dependencies in the boundary suite | tests | Eugene Potashkin | M | T3 | done | COMMIT |
| T15 | Rewrite the generator's sample to the flat shape | app | Eugene Potashkin | L | T2, T3 | done | COMMIT |
| T16 | Prove both crossings and the migration pass end to end through the host | tests | Eugene Potashkin | M | T9, T13 | done | COMMIT |
| T17 | Count database round trips for every command and publish the latency figures | tests | Eugene Potashkin | M | T7, T9, T12 | done | COMMIT |
| T18 | Rewrite AGENTS.md and the rule files to describe the two modules | docs | Eugene Potashkin | M | T9, T13, T15 | done | COMMIT |
| T19 | Write the Catalog and Orders READMEs and mark the old spec superseded | docs | Eugene Potashkin | S | T9, T13 | done | COMMIT |
| T20 | Fail the build when a retired term reappears | tests | Eugene Potashkin | S | T13, T15, T18, T19 | done | COMMIT |
| T21 | Dispatch domain events after the commit even when the caller has gone | infra | Eugene Potashkin | M | — | done | COMMIT |
| T22 | Run each module-event handler in a scope of its own | infra | Eugene Potashkin | M | — | done | COMMIT |
| T23 | Keep the 4xx status of a request the server refuses to read | ports | Eugene Potashkin | S | — | done | COMMIT |
| T24 | Answer 400 to a missing price, a missing product, a null line and a NUL character | app | Eugene Potashkin | M | — | done | COMMIT |
| T25 | Run the tests when AGENTS.md or a rule file changes | infra | Eugene Potashkin | S | — | done | COMMIT |
| T26 | Prove that a refused request makes no database round trip | tests | Eugene Potashkin | S | — | done | COMMIT |
| T27 | Pin the price snapshot across the modules and the Catalog's published contract | tests | Eugene Potashkin | M | T24 | done | COMMIT |
| T28 | Catch every spelling of a retired term and correct the kernel example | tests | Eugene Potashkin | S | — | done | COMMIT |
| T29 | Correct the documents and comments the code outgrew | docs | Eugene Potashkin | M | T21, T22, T23, T24, T25, T26, T27, T28 | done | COMMIT |
| T30 | Run the tests when a build input is renamed to a prose path | infra | Eugene Potashkin | S | — | done | COMMIT |
| T31 | Refuse a missing moment and a NUL character in the generator's sample | app | Eugene Potashkin | S | — | done | COMMIT |
| T32 | Catch the close spellings of a retired term | tests | Eugene Potashkin | S | — | done | COMMIT |
| T33 | Read script output without a pipe in the generator's verify scripts | infra | Eugene Potashkin | S | T30 | done | COMMIT |
| T34 | Correct the documents and comments the second review names | docs | Eugene Potashkin | M | T30, T31, T32, T33 | done | COMMIT |
| T35 | Read the sample's moment from TimeProvider instead of the request | app | Eugene Potashkin | S | — | done | COMMIT |
| T36 | Read the host file without a pipe in the generator | infra | Eugene Potashkin | S | — | done | COMMIT |
| T37 | Publish the full model-binding answers in the contract | docs | Eugene Potashkin | S | — | done | COMMIT |

**Total:** 37 tasks, ~17.25 person-days (S = a quarter day, M = half a day, L = one day).
