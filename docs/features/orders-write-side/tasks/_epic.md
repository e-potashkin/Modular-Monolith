# Epic — orders-write-side

> **Spec:** [spec.md](../spec.md) · **Design:** [sad.md](../sad.md) · **Data model:** [data-model.md](../data-model.md) · **API:** [openapi.yaml](../contracts/openapi.yaml) · **ADRs:** [adr/](../adr/)

## Goal

Replace the Orders module's generated sample slice with a real write side, and give the shared
kernel the in-module domain-event dispatcher its abstractions have declared since it was written.
A module author reading the finished module finds a worked answer to every convention `AGENTS.md`
states in prose; a calling service can place, confirm, cancel and read back an order, and a retried
placement yields one order rather than two.

## Scope

- **In:** the Orders module's five projects, its own folder of the shared wire contract, the shared
  kernel's persistence and dispatch, the module's migrations, the measurements spec §6 requires, and
  the generator's parity check.
- **Out:** publishing across a module boundary (roadmap step 5); listing, filtering, paging and
  caching (step 8); authentication, ownership, caller identity and any authorization decision —
  the example requires no authenticated caller at all (AC-10); modelling a product; pricing,
  payment, fulfilment and stock.

## Task map

```mermaid
flowchart LR
    T1[T1 infra]
    T2[T2 infra]
    T3[T3 domain]
    T4[T4 domain]
    T5[T5 migration]
    T6[T6 migration]
    T7[T7 app]
    T8[T8 app]
    T9[T9 app]
    T10[T10 app]
    T11[T11 ports]
    T12[T12 tests]
    T13[T13 tests]
    T14[T14 tests]
    T15[T15 docs]
    T16[T16 docs]
    T3 --> T4
    T3 --> T5
    T5 --> T6
    T3 --> T7
    T1 --> T8
    T2 --> T8
    T5 --> T8
    T6 --> T8
    T7 --> T8
    T4 --> T9
    T8 --> T9
    T8 --> T10
    T8 --> T11
    T9 --> T11
    T10 --> T11
    T8 --> T12
    T9 --> T12
    T8 --> T13
    T11 --> T14
    T11 --> T16
    T15 --> T16
```

**Waves** — what can run at the same time:

- **Wave 1:** T1 (infra), T2 (infra), T3 (domain), T15 (docs)
- **Wave 2:** T4 (domain), T5 (migration), T7 (app)
- **Wave 3:** T6 (migration)
- **Wave 4:** T8 (app)
- **Wave 5:** T9 (app), T10 (app), T13 (tests)
- **Wave 6:** T11 (ports), T12 (tests)
- **Wave 7:** T14 (tests), T16 (docs)

## Tasks

See [tracker.md](./tracker.md) for status. Machine contract: [tasks.json](../tasks.json).

| # | Task | Layer | Blocked by | DoD (short) |
|---|---|---|---|---|
| T1 | Expose tracked and untracked queryables from the shared repository | infra | — | Both queryables exist and the module registers the shared `Repository<Order>` directly |
| T2 | Dispatch domain events from a SaveChanges interceptor | infra | — | A committed save reaches every handler; a rolled-back one reaches none |
| T3 | Model the order aggregate, its lines and its placement event | domain | — | `Place` builds an order with its lines and refuses an empty line set |
| T4 | Add the lifecycle guard and the confirm and cancel moves | domain | T3 | All nine source-target transition pairs behave as the table says |
| T5 | Create the orders table and its unique caller reference, in the module's first migration | migration | T3 | orders.orders exists with its unique caller reference, and the migration applies and reverts cleanly |
| T6 | Map the order lines as an owned collection and add their migration | migration | T5 | `order_lines` exists with its composite key, and round-trips through the context |
| T7 | Validate the placement request's shape and ranges | app | T3 | Every bound in AC-02 is asserted at its boundary, and all failures report together |
| T8 | Place an order retry-safely, with the module's error catalog | app | T1, T2, T5, T6, T7 | Two identical placements leave one row and return one identifier |
| T9 | Confirm and cancel an order under the guard and the concurrency token | app | T4, T8 | Each refused transition returns its code and leaves the order unmoved |
| T10 | Read one order back through a projected query | app | T8 | The read returns all seven facts and writes nothing |
| T11 | Expose the four endpoints and their wire contract | ports | T8, T9, T10 | Four routes exist, all anonymous by decision, and the module maps no status code |
| T12 | Prove retry safety and lifecycle safety under concurrency | tests | T8, T9 | Both races behave as specified, and both tests go red when their rule is removed |
| T13 | Count the database round trips an order command issues | tests | T8 | A placement issues at most two round trips, and a third fails the build |
| T14 | Measure placement and read latency, and placement throughput | tests | T11 | Three figures are published by the build, and a miss does not fail it |
| T15 | Retarget the generator's parity check away from Orders | docs | — | The parity check passes against the rewritten Orders module |
| T16 | Remove every sample marker and verify none remains | docs | T11, T15 | No file under `src/` or `shared/` still carries the sample marker |

## Risks / Hard rules

- **≤ 2 database round trips per order command.** Deterministic, fails the build (spec §6). It is
  why the unfinished-follow-up mark is optimistic, and T13 is its measurement.
- **The module's own test suite stays ≤ 3 minutes.** T12 and T14 are the expensive ones; they share
  one container and one Respawn reset.
- **The example is unauthenticated by decision (AC-10).** Every Orders endpoint carries
  `[AllowAnonymous]`; the shared `ApiController` keeps `[Authorize]` and `ClosedByDefaultTests`
  still proves it. T11 carries the wording fix to `security.md` and `AGENTS.md`. **This example
  must not be deployed where it can be reached.**
- **No module maps a status code.** `ApiController` turns an `Error` into a response in one place.
- **The Domain layer references neither the mediator nor the ORM**, and an architecture test
  enforces it. ADR-0006 brings EF into the *Application* layer, which that rule never covered.
- **No retry on a concurrency conflict**, deliberately against `.claude/rules/database.md` — AC-06b
  requires the loser to be told to read again (ADR-0003, sad §11).
- **A module never reads another module's tables.** Product identifiers are recorded unresolved.
- **The sample marker stays in `.template/module/content/`** and is removed everywhere else.
- **No employer, vendor, product or internal-path name** enters the tree.

## Open items carried into implementation

- **API sync report, finding 5:** a transition whose handler fails after the commit has no
  acceptance criterion and no mark on the order. Owner `specify`, due before implementation.
  T9 records the current behaviour; it does not invent one.
- **`status` is an `integer` column and a string on the wire** (finding 4). T10 must map it in the
  projection or the host must register `JsonStringEnumConverter`.
