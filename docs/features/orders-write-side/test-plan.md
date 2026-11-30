---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead", "Implementing engineer"]
updated_at: "2026-11-28"
feature_size: "L"
---

# Test plan — orders-write-side

The module must place an order retry-safely, move it through `placed → confirmed | cancelled` under
a guard that survives two callers racing, read one order back without changing it, and hand the
domain events it raises to their handlers once the unit of work commits. Every criterion below is
verified by a test that **fails when its rule is removed** — `spec.md` §7 makes that the measure of
coverage, not a line count.

> **Levels only, no tools.** `implement` picks the runner, the container fixture and the state-reset
> mechanism from what `.claude/rules/testing.md` and the repository already use. Nothing here names
> one.

## Levels

| Level | Scope | Strategy (generic — no tool names) |
|---|---|---|
| Unit | Pure logic: the factory's guard, the transition table, the validator's bounds, and the structural checks over the tree. No I/O. | In-memory, no external dependency. A mapping configuration is unit-testable the same way — build the model, assert on its metadata. |
| Integration | The module against the real database it owns. | An ephemeral real database (throwaway container) spun up per suite, state reset between tests. **Never a mocked store** — mapping errors and constraint violations surface nowhere else. |
| Contract | The wire types under `shared/ModularMonolith.Contracts/Orders/`, against `contracts/openapi.yaml`. | Assert the real shape against the agreed contract; a shape change must break a test before it breaks a caller. |
| E2E | Two flows through the module's real HTTP entry point. | The flow exercised through the running host against an ephemeral database. |
| Load | The three numeric targets in `spec.md` §6 that publish a figure. | The load tool already in your repo, or e.g. k6 or Locust. |

Component, visual-regression and e2e-through-UI are **N/A**: `sad.md` declares
`target_surfaces: [backend-service]` and the feature has no UI.

## AC coverage

| AC (spec.md §5) | Test name (intent-based) | Level | Expected outcome |
|---|---|---|---|
| AC-01 happy placement | an order is recorded with its lines and the system's own moment | unit + integration + e2e | the order and its lines are stored, the moment is the system's, the identifier comes back |
| AC-01 wire shape | the placement request and response match the agreed contract | contract | the wire records carry exactly the agreed fields, and no caller-supplied moment |
| AC-02 invalid input | a malformed placement is refused naming every wrong field | unit | nothing is recorded; the answer names each wrong field and what it must be |
| AC-02b one product on two lines | a placement naming one product twice is refused | unit | nothing is recorded; the answer names the repeated product |
| AC-02b at the database | the database refuses two lines naming one product | integration | the composite key rejects the second line, so the rule holds without the validator |
| AC-03 no order lines | an order with no lines is refused by the factory | unit | the factory refuses to build it and raises no event; nothing is recorded |
| AC-04 retry is retry-safe | the same placement sent twice leaves one order | integration | one row, success both times, the first identifier returned twice |
| AC-04b concurrent retries | simultaneous identical placements leave one order | integration | exactly one row; every attempt receives the same identifier |
| AC-04c reference reused for a different order | the same reference with different lines is refused | integration | no second row; the answer says the reference already names a different order |
| AC-05 confirming | a placed order is confirmed | unit + integration + e2e | the stored state is confirmed, re-read from the database |
| AC-05b cancelling | a placed order is cancelled | unit + integration | the stored state is cancelled, re-read from the database |
| AC-06 the lifecycle has no way back | every forbidden move over the whole transition table is refused | unit + integration + e2e | the order is left as it is, and the answer says its state forbids the move |
| AC-06b two transitions racing | a confirm and a cancel racing leave one winner | integration | exactly one move takes effect; the loser is told to read the order again |
| AC-07 acting on an unknown order | confirming or cancelling an unknown identifier is refused | integration | nothing is written; the answer says the order was not found |
| AC-08 reading an order back | one order is returned with all seven facts and nothing changes | integration | lines, reference, state, the placed moment and the follow-up fact come back; nothing is written |
| AC-08 wire shape | the order response matches the agreed contract | contract | the response carries the agreed fields, with the state as a word rather than a number |
| AC-09 reading an unknown order | fetching an unknown identifier is refused | integration | the answer says the order was not found; nothing is written |
| AC-10 no authentication, by decision | every route is served with no scheme registered | integration | all four routes answer and the action is performed, because every endpoint opts out |
| AC-10 the shared default is untouched | an endpoint that does not opt out still cannot be satisfied | integration | the existing closed-by-default test still passes on its own controller, unchanged |
| AC-11 identifiers this module does not own | product identifiers are recorded without being resolved | integration | the order stores them as given; no other module's data is read |
| AC-12 the module teaches the convention | no file under the source tree still carries the sample marker | unit | the marker sweep finds nothing under the module or its wire-contract folder, and still finds the generator's own template content |
| AC-13 events reach their handlers after the commit | a committed unit of work reaches every handler; an uncommitted one reaches none | integration | every registered handler runs, failures are collected not thrown, and one pass is made |
| AC-13b a handler failing after the commit | the order is stored, marked incomplete, and the retry attempts the work again | integration | first answer fails naming the stored order; the retry succeeds with the first identifier and clears the mark |
| AC-14 the schema travels with the module | the migration pass creates the module's tables in its own schema | integration | the platform's tables migrate first, the module's land in its own schema with its own history table, and the pass reports what it applied |

**Every one of the 20 criteria has at least one row.** None is folded into another's happy path.

## Edge cases / error paths

Each row below is its own test, not a branch inside a happy-path test.

- **Reference blank, or longer than 64 characters** → refused, naming the field and its bound. Tested at 0, 1, 64 and 65 characters.
- **Quantity outside 1…10,000** → refused, naming the field and its bounds. Tested at 0, 1, 10,000 and 10,001.
- **More than 100 order lines** → refused, naming the bound. Tested at 100 and 101.
- **A product identifier that is not a GUID** → refused, naming the field.
- **Two fields wrong at once** → both reported in one answer; the validator does not stop at the first.
- **A well-formed product identifier naming nothing real** → **accepted and stored**. Resolving it would mean reading another module's tables.
- **Same reference, same lines in a different order** → success, the first identifier. Line order does not matter to the comparison.
- **Same reference, different quantities** → refused; no second order.
- **Confirming a confirmed order, cancelling a cancelled one** → refused the same way a forbidden move is. Repeating an applied move is not a retry.
- **A transition losing a race** → told the order changed underneath it and to read it again. **Not retried on the caller's behalf.**
- **A retry while follow-up work is still failing** → fails again, and the order is left for the next attempt.
- **A unit of work that does not commit** → its events reach nobody.
- **One handler of three failing** → the other two still run; all failures are collected and returned.
- **An event raised inside a handler** → not dispatched in the same pass.
- **A database holding the sample's duplicate references** → the unique-index migration fails loudly. That is the intended direction to fail.
- **No authentication scheme registered, an Orders route** → **served normally.** That is AC-10: the example is callable in a fresh checkout.
- **No authentication scheme registered, an endpoint that does not opt out** → the request raises rather than answering as a rejected token. Deliberate; it names what is missing. AC-10 does not weaken this, and the existing test must keep passing untouched.
- **A deployment registers a scheme and sends no token to an Orders route** → still served. The opt-out wins, which is why a real service deletes it with the example.

## Test data

- **Seed strategy:** factories matching `data-model.md` — one building a placed order with given lines, one building an order whose follow-up work is unfinished. Product identifiers are freshly minted version 7 values that name nothing and are never resolved.
- **Integration dependency:** an **ephemeral real database** (throwaway container), never a mocked store. Mapping errors, the unique index and the concurrency token surface nowhere else.
- **Cleanup boundary:** **per-test** state reset, with **one container shared across the module's suite**. The concurrency tests are the expensive ones and must not each start a database — `sad.md` §11 records the 3-minute budget this protects.
- **Determinism:** time comes from an injected provider, never the ambient clock. Concurrency tests drive their attempts from one barrier so the overlap is real, and never synchronise by sleeping.
- **No personal data anywhere.** An order records no owner, no claim and no caller identity, so no fixture carries a name, an address or a contact detail.

## NFR validation (load)

Three of `spec.md` §6's numeric targets publish a figure and do **not** fail the build. The other
numeric targets are deterministic and belong above, not here.

- **Latency p95, placing an order ≤ 200 ms** → scenario: 20 warm-up requests, then 200 measured against an ephemeral database on the build's hardware; assert the reported p95 and publish it. A miss reports, it does not fail.
- **Latency p95, fetching one order ≤ 100 ms** → scenario: the same shape, 20 warm-up and 200 measured; publish the p95.
- **Throughput ≥ 50 requests per second for placing an order** → scenario: 10 seconds of warm-up, then **30 seconds measured** at a fixed concurrency; publish the rate and assert no error-rate regression. Each request mints a fresh caller reference, or the run measures the retry path instead of placement.

**Placement:** both latency runs live in the module's own suite. The 30-second throughput run is
**gated behind a category** so a local invocation skips it — a 30-second measured window inside a
3-minute budget is the risk `sad.md` §11 already names.

Two further numeric targets are **not** load tests: **≤ 2 database round trips per order command**
and **suite duration ≤ 3 minutes** are deterministic and fail the build. The round-trip counter is
an integration-level test; the suite budget is a property of the whole suite.

## CI placement

- **On every pull request:** unit, contract, integration, the two e2e flows, and both latency runs. The deterministic concurrency tests and the round-trip counter run here too and **fail the build** — they are the point.
- **On a schedule or pre-release:** the throughput run, behind its category.
- **After any change to the template, the wrapper or the shared kernel:** the generator's verification scripts, including the migration apply-and-revert cycle that proves AC-14 and the retargeted parity check.
- The repository's change classifier already decides which jobs a change runs, by exclusion: every job runs unless the change provably cannot reach it.
