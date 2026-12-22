---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead", "Implementing engineer"]
updated_at: "2026-12-22"
feature_size: "L"
---

# Test plan — example-modules-catalog-orders

The feature replaces the one Orders example with two example modules. The Catalog owns products.
Orders owns orders and reaches the Catalog through the Catalog's contracts only: one service
contract call when an order is placed, and one module event when a product is discontinued. The
feature also removes the follow-up machinery from the shared kernel, the generator's sample and
the rule files. Every criterion below is verified by a test that **fails when its rule is
removed** — `spec.md` §7 makes that the measure of coverage, not a line count.

> **Levels only, no tools.** `implement` picks the runner, the container fixture and the
> state-reset mechanism from what `.claude/rules/testing.md` and the repository already use.
> Nothing here names one.

## Levels

| Level | Scope | Strategy (generic — no tool names) |
|---|---|---|
| Unit | Pure logic: a factory, a transition method, a validator's bounds, the in-memory event bus, and the structural checks over the source tree and the rule files. No I/O beyond reading the repository's own files. | In-memory, no external dependency. |
| Integration | One module, or the shared kernel, against the real database it owns. | An ephemeral real database (throwaway container) spun up per suite, state reset between tests. **Never a mocked store.** |
| Contract | A boundary two participants agree on: the wire types under `shared/ModularMonolith.Contracts/`, against `contracts/openapi.yaml`; and the Catalog's module contracts, against `contracts/events.md` and ADR-0001. | Assert the real shape against the agreed contract. A shape change must break a test before it breaks a caller. |
| E2E | A full flow through its real entry point: the running host for the two boundary crossings, the command line for the migration pass and the generator. | The flow exercised against an ephemeral database, with both modules loaded. |
| Load | The three latency targets in `spec.md` §6 that publish a figure. | The load tool already in your repo, or e.g. k6 or Locust. |

Component, visual-regression and e2e-through-UI are **N/A**: `sad.md` declares
`target_surfaces: [backend-service]` and the feature has no UI.

## AC coverage

The owner confirmed four level decisions on 2026-12-22:

1. **E2E covers three flows only**: placing an order, open orders following a discontinued
   product, and the migration pass. Every other criterion uses a faster level.
2. **Contract tests cover both agreements**: the HTTP wire shapes and the Catalog's module
   contracts.
3. **AC-15 gets structural tests.** `review` still judges what a test cannot: that a use case
   reads as one method.
4. **The default rule for the rest**: a validator, a factory or a transition method gets a unit
   test; anything that stores or reads data gets an integration test; every error criterion gets
   its own row.

| AC (spec.md §5) | Test name (intent-based) | Level | Expected outcome |
|---|---|---|---|
| AC-01 adding a product | the factory builds an active product and records that it was added | unit | the product is active, carries the given name and price, and holds one product-added event |
| AC-01 adding a product | an added product is stored and its identifier comes back | integration | one active product is stored, re-read from the database; the answer is its identifier |
| AC-01 a shared name | a second product with a name already in use is accepted | integration | two products with one name are stored, each with its own identifier |
| AC-01 wire shape | the add-product request and response match the agreed contract | contract | the wire types carry exactly the agreed fields |
| AC-02 an invalid product | a product with a blank name, a name that is too long, a name with a NUL character, no price or a negative price is refused | unit | the answer names the wrong field and what it must be, for each of the five faults |
| AC-02 nothing stored | a refused product leaves the catalog unchanged | integration | no product is stored; the refusal reaches the caller with the field named |
| AC-04 discontinuing | the transition method moves an active product to discontinued and records it | unit | the product status is discontinued and the product holds one product-discontinued event |
| AC-04 discontinuing | a discontinued product is stored as discontinued | integration | the stored product status is discontinued, re-read from the database |
| AC-04b discontinued is final | the transition method refuses a product that is already discontinued | unit | the product is unchanged, no event is recorded, and the method returns the reason |
| AC-04b discontinued is final | discontinuing a discontinued product changes nothing | integration | nothing is written; the caller is told the product is already discontinued |
| AC-04c unknown product | discontinuing a product the Catalog does not hold is refused | integration | nothing is written; the caller is told the product was not found |
| AC-05 reading one product | one product is shown with its product status | integration | an active product and a discontinued product each come back with the right status; nothing is written |
| AC-05 listing a page | a page comes back with the total, ordered by name and then by identifier | integration | the page holds active and discontinued products alike, in that order, with the total number of products |
| AC-05 wire shape | the product response and the page response match the agreed contract | contract | the wire types carry exactly the agreed fields, with the product status as a word |
| AC-05b unknown product | reading a product the catalog does not hold is refused | integration | the caller is told the product was not found; nothing is written |
| AC-05b page out of bounds | a page number below one, or a page size below one or above 100, is refused | unit | the answer names the wrong value and what it must be |
| AC-05b reads nothing else | a refused list request does not reach the database | integration | the caller gets the refusal and the request makes no database round trip |
| AC-06 placing an order | the factory builds a placed order with a price snapshot on each line | unit | the order is placed, each line carries its product, quantity and price, and the order holds one order-placed event |
| AC-06 placing an order | a placed order is stored with the catalog's price at that moment | integration | the order and its lines are stored; each line's price equals the product's price when the order was placed, and stays so after the product's row is altered directly |
| AC-06 placing an order | an order is placed through the host against a product added through the host | e2e | the order's identifier comes back, and reading the order shows the state placed and the price snapshot |
| AC-06 wire shape | the placement request and response match the agreed contract | contract | the wire types carry exactly the agreed fields, and no caller-supplied price |
| AC-07 an invalid order | an order with no lines, too many lines, a null line, a line that names no product, a quantity out of bounds or one product on two lines is refused | unit | the answer names the wrong part and what it must be, for each of the six faults |
| AC-07 nothing stored | a refused order leaves nothing behind and the Catalog is not asked | integration | no order is stored and the request makes no database round trip |
| AC-08 the catalog decides | an order naming a product the Catalog does not hold is refused | integration | nothing is stored; the caller is told that product is not held |
| AC-08 the catalog decides | an order naming a discontinued product is refused | integration | nothing is stored; the caller is told that product is discontinued, a reason distinct from "not held" |
| AC-08 every refused product | an order naming several products that cannot be ordered lists each one | integration | one answer names every refused product with its own reason and names no product that can be ordered |
| AC-08 asked once | Orders asks the Catalog once for all the order's products | integration | one read through the service contract, whether the order has one line or 100 |
| AC-08 the service contract | the Catalog's verdict per product matches the agreed contract | contract | one verdict per product asked about, each one of: can be ordered with its price, not held, discontinued |
| AC-09 confirming or cancelling | the transition methods move an open order and record the move | unit | the order is confirmed, or cancelled, and holds one event for the move |
| AC-09 confirming or cancelling | a confirmed order and a cancelled order are stored in their new state | integration | each stored state is re-read from the database |
| AC-10 final states | every move from a confirmed or a cancelled order is refused | unit | over all four combinations the order is unchanged, no event is recorded, and the method returns the reason |
| AC-10 final states | a refused move changes nothing in the database | integration | nothing is written; the caller is told the order cannot make that move from its current state |
| AC-11 unknown order | confirming or cancelling an order the module does not hold is refused | integration | nothing is written; the caller is told the order was not found, for each of the two moves |
| AC-12 reading an order back | one order is shown with its state, its placed moment and its lines | integration | every line comes back with its product, quantity and price snapshot; nothing is written |
| AC-12 wire shape | the order response matches the agreed contract | contract | the response carries the agreed fields, with the state as a word, and none of the retired fields |
| AC-12b unknown order | reading an order the module does not hold is refused | integration | the caller is told the order was not found; nothing is written |
| AC-13 the Catalog publishes | the Catalog's domain-event handler turns "product discontinued" into the module event | unit | the event bus receives one module event carrying the product's identifier |
| AC-13 the reaction | the reaction cancels the open orders that carry the product and no others | integration | of four orders, the two open ones carrying the product are cancelled and each records the move; the confirmed one and the open one without the product are unchanged |
| AC-13 the whole crossing | discontinuing a product through the host cancels its open orders | e2e | within 5 seconds both open orders read back as cancelled, and the other two read back unchanged |
| AC-13 the module event | the product-discontinued module event matches the agreed contract | contract | the event carries the product's identifier and nothing else |
| AC-13b a failing reaction is not retried | the event bus logs a failing handler and moves on | unit | the failure is logged, the event is not delivered again, and the next event is still delivered |
| AC-13b all or none | a reaction that fails on its save cancels none of the orders | integration | every open order carrying the product stays open |
| AC-13b the Catalog does not wait | a failing reaction does not reach the caller that discontinued the product | e2e | the caller is told the discontinuation succeeded, the product reads back as discontinued, the orders read back as open, and the failure is logged |
| AC-13b a stopped process | an event still waiting when the host stops is lost | unit | after the bus stops and a new one starts, no handler receives the event |
| AC-14 no authentication, by decision | every route of the Catalog and of Orders is served with no credentials | integration | all eight routes answer and the action is performed, because every endpoint opts out |
| AC-14 the shared default is untouched | an endpoint that does not opt out still refuses an unauthenticated caller | integration | the existing closed-by-default test passes on its own controller, unchanged |
| AC-15 flat handlers | no command handler in either module derives from a base class | unit | the structural check passes on both modules and fails against a fixture handler that has a base class |
| AC-15 aggregates | each aggregate is built through one factory and changed only through its methods | unit | no aggregate has a public constructor or a public setter; the check fails against a fixture that has one |
| AC-15 the conventions table | every entry in the conventions table of `AGENTS.md` names something that exists | unit | each named type or member is found in the tree; a row naming a missing symbol fails the check |
| AC-16 the first failure stops the rest | a failing domain-event handler stops dispatch and fails the save | integration | the change stays stored; the second handler and a second waiting event do not run; nothing delivers the event again |
| AC-16 the log | the failure is logged with the event's name and no content | unit | the log entry names the event type and the handler type and carries no field of the event |
| AC-16 the answer | an unhandled failure is answered with one fixed body | unit | the caller learns the request failed and gets no business reason and no exception text |
| AC-16 the worked instance | the Catalog's publishing handler fails | integration | the product stays discontinued, the request reports failure, and the event bus receives nothing |
| AC-16b the machinery is gone | no file under the modules, the shared kernel, the generator's sample or the rule files mentions a retired term | unit | the search finds nothing for each retired term, and fails against a fixture file that carries one |
| AC-16b the rule is gone | the boundary suite no longer requires a handler to take the dispatch result | unit | the rule and its test are absent, and a handler that takes no dispatch result passes the suite |
| AC-17 one direction | Orders depends on the Catalog's contracts only | unit | the boundary suite passes on the tree and fails against a fixture where Orders reaches another part of the Catalog |
| AC-17 the other direction | the Catalog depends on no part of Orders | unit | the suite fails against a fixture where the Catalog references Orders, its contracts included |
| AC-17 no cycle | the contract dependencies of every module present form no cycle | unit | the suite fails against a fixture of two modules that reference each other's contracts |
| AC-18 the generated module | a generated module builds and shows the flat shape | e2e | the generator's own verification scripts pass against the rewritten sample: it builds, its handler has one plain save, and its aggregate has a factory and a transition method |
| AC-19 the migration pass | the migration pass prepares an empty database for both modules | e2e | the platform's tables come first, then the Catalog's and the Orders module's, each in its own schema with its own migration history |
| AC-19 the Catalog's migration | the Catalog's migrations apply and revert against a real server | integration | applying creates the Catalog's table in its own schema; reverting removes it; the schema and the history may remain |
| AC-19 the Orders migration | the Orders module's migrations apply and revert against a real server | integration | applying creates the Orders tables in their own schema without the retired columns; reverting removes them |

**Every one of the 24 criteria has at least one row.** The 11 error, invariant and authorization
criteria — AC-02, AC-04b, AC-04c, AC-05b, AC-07, AC-10, AC-11, AC-12b, AC-13b, AC-14 and AC-16 —
each have rows of their own. None is a branch inside a happy-path test.

AC-18 is at the e2e level because the generator runs through its real entry point in a scratch
copy. It is not a fourth flow through the host: the scripts in `.template/module/verify/` exist
today and this feature changes what they check.

## Edge cases / error paths

Each row below is its own test, not a branch inside a happy-path test.

**Catalog**

- **A name of exactly 200 characters, and of 201** → 200 is accepted, 201 is refused naming the field and its bound.
- **A name that is empty, or holds only spaces** → refused as blank.
- **A price of zero** → accepted. Only a negative price is refused.
- **A name and a price both wrong** → both reported in one answer.
- **A list request that names no page size** → 20 products.
- **A page number past the last page** → no products, and the same total.
- **Two products with one name across a page border** → each keeps its place on a repeated read, because the identifier breaks the tie.
- **A page size of 1, 100 and 101; a page number of 0 and 1** → 1 and 100 are served, 101 is refused; page 0 is refused, page 1 is served.
- **An empty catalog** → an empty page and a total of zero.

**Orders**

- **Exactly 100 lines, and 101** → 100 is accepted, 101 is refused naming the bound.
- **A quantity of 0, 1, 10,000 and 10,001** → 1 and 10,000 are accepted; 0 and 10,001 are refused naming the bounds.
- **One product on two lines** → refused naming the repeated product, before the Catalog is asked.
- **A product identifier that is not well formed** → refused naming the field.
- **One order naming a product that can be ordered, one not held and one discontinued** → refused; the answer lists the last two, each with its own reason.
- **A product's price changed after the order was placed** → the order still shows the price snapshot.
- **Confirming a confirmed order, cancelling a cancelled one** → refused the same way a forbidden move is.

**The two crossings**

- **An open order carrying the discontinued product and another product** → the whole order is cancelled.
- **A discontinued product that no open order carries** → the reaction writes nothing and logs no failure.
- **The reaction delivered twice for one product** → the second run finds no open order and changes nothing.
- **Two domain-event handlers, the first failing** → the second does not run.
- **A handler that fails after another event is already waiting** → the waiting event's handlers do not run.
- **A handler failing on the event bus** → the reader survives and delivers the next event.

**Access**

- **No credentials, any Catalog or Orders route** → served normally. That is AC-14.
- **No credentials, an endpoint that does not opt out** → refused. The existing test must keep passing untouched.

**Accepted and not tested.** `spec.md` §1 and AC-13 accept two races: an order placed while the
product is being discontinued can stay open, and an open order can be confirmed before the
reaction reaches it. No test asserts either outcome, because neither is a rule. No test may
depend on the order of the HTTP answer and the reaction, which `sad.md` §6 does not guarantee.

## Test data

- **Seed strategy:** the fixtures `data-model.md` names. `ProductFixtures.Active`,
  `ProductFixtures.Discontinued` and `ProductFixtures.Many(count)` for the Catalog.
  `OrderFixtures.Placed`, `OrderFixtures.Confirmed` and `OrderFixtures.Cancelled` for Orders. Each
  fixture builds its aggregate through the factory and the transition methods, never by setting a
  column.
- **Orders tests at the integration level use real Catalog rows.** Both modules run in one
  process against one database, so a product is seeded through the Catalog's own fixture. No test
  replaces the Catalog's service contract with a stub, except the one that counts the calls.
- **Integration dependency:** an **ephemeral real database** (throwaway container), never a
  mocked store. The mapping, the composite key of an order line and the two indexes surface
  nowhere else.
- **Cleanup boundary:** **per-test** state reset, with **one container shared across each
  suite**. The reset covers the `catalog` schema and the `orders` schema in any suite that loads
  both modules.
- **Waiting for the reaction:** a test polls for the expected state with a ceiling of 5 seconds
  (`spec.md` §6) and never sleeps for a fixed time. A test that asserts orders **stay open**
  waits for a signal first — the logged failure, or a test handler that reports it has run — and
  only then reads the orders.
- **Forcing a failure:** a test registers a handler that fails on purpose. Production code gains
  no switch for it.
- **The 10,000-product measurement** seeds its rows once, in one bulk write, inside the test that
  measures. The per-test reset removes them.
- **Determinism:** time comes from an injected provider, never the ambient clock. Identifiers are
  fresh GUID version 7 values.
- **No personal data anywhere.** Product names are neutral strings such as `Product 0001`.

## NFR validation (load)

Three targets of `spec.md` §6 publish a figure and do **not** fail the build. The spec sets a
request count for each and no request rate, so each scenario sends one request after another.

- **Latency p95, placing an order ≤ 200 ms** → scenario: 20 warm-up requests, then 200 measured, against an ephemeral database; publish the p95 and compare it with 200 ms. A miss reports, it does not fail.
- **Latency p95, reading one order or one product ≤ 100 ms** → scenario: the same shape for each of the two reads, 20 warm-up and 200 measured; publish each p95 and compare it with 100 ms.
- **Latency p95, listing one page of 50 products from 10,000 ≤ 150 ms** → scenario: seed 10,000 products, then 20 warm-up and 200 measured list requests with a page size of 50; publish the p95 and compare it with 150 ms.

**Placement:** every run lives in `tests/ModularMonolith.Host.Tests/ExampleModulesPerformanceTests.cs`, as `spec.md` §6 says.

The other numeric targets are deterministic. They are **not** load tests and each one **fails
the build**, except the suite duration:

| Target (`spec.md` §6) | Test name | Level | Expected outcome |
|---|---|---|---|
| ≤ 2 database round trips per command | every command of either module stays inside the round-trip budget | integration | each of the five commands makes at most two round trips before its commit; a third fails the test. Placement makes one read and one write |
| Largest page of 100 products | a request for 101 products is refused | unit | covered by the AC-05b row "page out of bounds" |
| Open orders follow within 5 s | covered by the AC-13 row "the whole crossing" | e2e | the wait has a ceiling of 5 seconds |
| Boundary direction, 0 forbidden references and 0 cycles | covered by the three AC-17 rows | unit | one broken fixture for each direction and one for a cycle |
| 0 new external dependencies | the readiness probe checks the same dependencies as before | integration | the probe's dependency count is unchanged by this feature |
| Migration reversibility, 0 failures over 1 cycle | covered by the two AC-19 migration rows | integration | one apply-and-revert cycle for each module |

**Suite duration ≤ 3 minutes for each module's own tests** has no test. A person reads the figure
the automated build prints, and a miss does not fail the build (`spec.md` §6).

## CI placement

- **On every pull request:** every level in this plan — unit, contract, integration, the e2e
  flows through the host and the three latency runs. The automated build tests the whole
  solution in one job (`spec.md` §6). The round-trip counter and the structural checks run here
  and **fail the build**.
- **On a schedule or pre-release:** nothing. No scenario in this plan is long enough to need it.
- **After any change to the template, the wrapper or the shared kernel:** the generator's
  verification scripts, which carry the AC-18 row and the generated-module half of the migration
  check.
- The repository's change classifier already decides which jobs a change runs, by exclusion.
