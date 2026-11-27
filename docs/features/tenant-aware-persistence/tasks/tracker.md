# Tracker — tenant-aware-persistence

> Status of every task in the epic. `implement` updates **Status** and **Step** after every
> subagent it runs (and commits them with the task), so this table shows where the run is right now.
> Status: `todo` · `in_progress` · `blocked` · `review` · `done`.
> Step: `SELECT` · `RED` · `GREEN` · `REFACTOR` · `GATE` · `REVIEW` · `COMMIT` (`—` before the task starts).
> A `blocked` row carries its reason in Step, e.g. `GATE — lint red after 3 retries`.

| # | Task | Layer | Owner | Estimate | Blocked by | Status | Step |
|---|---|---|---|---|---|---|---|
| T1 | Give the registry a credential-free location column and make it unique | migration | Eugene Potashkin | M | — | todo | — |
| T2 | Cache the tenant registry with an absolute expiry | infra | Eugene Potashkin | M | — | todo | — |
| T3 | Hold one connection pool per tenant, sized by the service | infra | Eugene Potashkin | L | T1 | todo | — |
| T4 | Make a scope carry one tenant for its whole life, and refuse work without one | app | Eugene Potashkin | M | — | todo | — |
| T5 | Give a module tenant-aware data access from one registration call | infra | Eugene Potashkin | M | T3, T4 | todo | — |
| T6 | Establish the tenant before routing, or refuse identically | ports | Eugene Potashkin | L | T2, T4 | todo | — |
| T7 | Warn at startup when a caller may choose their own tenant | ports | Eugene Potashkin | S | T6 | todo | — |
| T8 | Record why a request was refused without telling the caller | ports | Eugene Potashkin | S | T6 | todo | — |
| T9 | Run background work for every tenant under the migration failure policy | app | Eugene Potashkin | M | T2, T4 | todo | — |
| T10 | Compose the host so the tenancy pieces run in the right order | wiring | Eugene Potashkin | M | T5, T6, T9 | todo | — |
| T11 | Prove isolation with two tenants against databases the test creates | tests | Eugene Potashkin | M | T10 | todo | — |
| T12 | Prove unknown and disabled tenants cannot be told apart by timing | tests | Eugene Potashkin | S | T10 | todo | — |
| T13 | Prove the connection figures are the service’s, not the registry’s | tests | Eugene Potashkin | M | T10 | todo | — |
| T14 | Write down what a module author must do, and what they must never do | docs | Eugene Potashkin | S | T10 | todo | — |

**Total:** 14 tasks, ~12 person-days.
