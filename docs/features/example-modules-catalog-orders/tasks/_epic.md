# Epic — example-modules-catalog-orders

> **Spec:** [spec.md](../spec.md) · **Design:** [sad.md](../sad.md) · **Data model:** [data-model.md](../data-model.md) · **API:** [openapi.yaml](../contracts/openapi.yaml) · **Events:** [events.md](../contracts/events.md) · **ADRs:** [adr/](../adr/)

## Goal

This epic replaces the one Orders example with two example modules that depend in one direction.
A module author can then read any command handler top to bottom, and sees both ways one module
reaches another: a service contract call and a module event. The shared kernel, the generator's
sample and the rule files describe the same simple shape (`spec.md` §2).

## Scope

- **In:** the shared kernel (event bus, dispatcher, exception handler), the new Catalog module, the
  reworked Orders module, the public wire contract, the boundary suite, the generator's sample and
  its verification scripts, `AGENTS.md`, seven rule files and two module READMEs. Target surface:
  `backend-service` only, so there is no `ui` task.
- **Out:** service-to-service messaging (no broker, no outbox), safety when two moves race,
  retry-safe placement, guaranteed delivery of a module event, stock and payment, a price change,
  authentication and authorization (`spec.md` §3). `docs/roadmap.md` is updated at `ship`.

## Task map

The order is kernel first, then the modules, then the checks that need both modules. The
generator's sample (T15) and the cycle rule (T14) run beside the module work.

```mermaid
flowchart LR
    T1["T1 event bus"]
    T2["T2 500 handler"]
    T3["T3 stop and throw, delete machinery"]
    T4["T4 Catalog module, Product"]
    T5["T5 Catalog migration"]
    T6["T6 add product"]
    T7["T7 read and list products"]
    T8["T8 Catalog contracts"]
    T9["T9 discontinue and publish"]
    T10["T10 Orders removals"]
    T11["T11 Order transitions"]
    T12["T12 place against Catalog"]
    T13["T13 reaction"]
    T14["T14 cycle rule"]
    T15["T15 generator sample"]
    T16["T16 end to end"]
    T17["T17 round trips, latency"]
    T18["T18 rule files"]
    T19["T19 READMEs"]
    T20["T20 retired-terms test"]
    T3 --> T4
    T4 --> T5
    T5 --> T6
    T5 --> T7
    T5 --> T8
    T1 --> T9
    T2 --> T9
    T6 --> T9
    T8 --> T9
    T3 --> T10
    T10 --> T11
    T8 --> T12
    T11 --> T12
    T1 --> T13
    T12 --> T13
    T3 --> T14
    T2 --> T15
    T3 --> T15
    T9 --> T16
    T13 --> T16
    T7 --> T17
    T9 --> T17
    T12 --> T17
    T9 --> T18
    T13 --> T18
    T15 --> T18
    T9 --> T19
    T13 --> T19
    T13 --> T20
    T15 --> T20
    T18 --> T20
    T19 --> T20
```

Execution waves. Tasks in one wave can run in parallel unless the lane note says otherwise.

```
wave 1   T1   T2   T3                      kernel
wave 2   T4   T10  T14  T15                Catalog starts · Orders starts · rule · sample
wave 3   T5   T11
wave 4   T6 -> T7 (one lane)   T8
wave 5   T9   T12
wave 6   T13  T17
wave 7   T16  T18  T19
wave 8   T20
```

Lanes that `implement` must serialize:

- **Orders lane:** T10, T11, T12, T13. All four edit `Order.cs`, the handlers and the Orders tests.
- **Catalog controller lane:** T6, T7, T9. All three edit `ProductsController` and the Catalog tests.
- **Migration order:** T5 (layer `migration`), then the two Orders tasks that regenerate the one
  Orders migration, T10 and T12.
- **Boundary suite:** T3, then T14.

## Tasks

See [tracker.md](./tracker.md) for status. Machine contract: [tasks.json](../tasks.json).

| # | Task | Layer | Blocked by | DoD (short) |
|---|---|---|---|---|
| T1 | [Deliver module events through an in-memory event bus with a hosted reader](./t1-in-memory-event-bus.md) | infra | — | a test publishes an event and a handler receives it within 5 s |
| T2 | [Answer every unhandled exception with one fixed 500 body](./t2-unhandled-exception-handler.md) | ports | — | a host test asserts status 500, `code` = `Server.UnexpectedFailure` and a body without the exception message |
| T3 | [Stop domain-event dispatch at the first failure and delete the follow-up machinery from the kernel](./t3-stop-and-throw-dispatch.md) | infra | — | a kernel test proves the first failing handler stops later handlers and later events, and the save throws `DomainEventDispatchException` |
| T4 | [Scaffold the Catalog module and model the Product aggregate](./t4-catalog-module-and-product.md) | domain | T3 | unit tests for `Product.Add` and `Product.Discontinue` pass, including the refused second move |
| T5 | [Create the Catalog module's initial migration](./t5-catalog-initial-migration.md) | migration | T4 | the generated migration matches the staged pair column by column and index by index |
| T6 | [Add a product through a flat handler and an open endpoint](./t6-add-product.md) | app | T5 | an end-to-end test stores an active product, gets 201 with `id` and `Location`, and reads `ProductAdded` on the aggregate |
| T7 | [Read one product and list products by page number with a total](./t7-read-and-list-products.md) | app | T5 | a list test over more products than one page asserts order, page content and total |
| T8 | [Publish the Catalog contracts and answer one verdict per product](./t8-catalog-service-contract.md) | app | T5 | an integration test over active, discontinued and unknown identifiers asserts the three distinct verdicts |
| T9 | [Discontinue a product and publish the module event from a domain-event handler](./t9-discontinue-product-and-publish.md) | app | T1, T2, T6, T8 | tests cover 204, 404 and 409 with the stored status asserted each time |
| T10 | [Remove the caller reference, the follow-up mark and the concurrency token from Orders](./t10-orders-remove-reference-mark-token.md) | domain | T3 | `grep -rniE 'Reference|FollowUp|Reraise|xmin|DbUpdateConcurrency|ChangedConcurrently' src/Modules/Orders shared/ModularMonolith.Contracts/Orders` finds no retired use |
| T11 | [Return the refusal reason from Order.Confirm and Order.Cancel](./t11-order-transition-methods.md) | domain | T10 | unit tests cover every pair of current state and move |
| T12 | [Place an order through the Catalog's service contract with a price snapshot on each line](./t12-place-order-against-catalog.md) | app | T8, T11 | `PlaceOrderCommandHandler.cs` is at most 60 lines, with no base class and no catch |
| T13 | [Cancel the open orders for a discontinued product in one save](./t13-cancel-open-orders-reaction.md) | app | T1, T12 | the four-order test of AC-13 passes by polling within 5 s, with no assertion on the order of events |
| T14 | [Forbid cycles among module contract dependencies in the boundary suite](./t14-contract-cycle-rule.md) | tests | T3 | the cycle rule passes over every module present |
| T15 | [Rewrite the generator's sample to the flat shape](./t15-generator-sample-flat-shape.md) | app | T2, T3 | all eight `verify*.sh` scripts and `ci-generate-and-build.sh` exit 0 |
| T16 | [Prove both crossings and the migration pass end to end through the host](./t16-cross-module-end-to-end.md) | tests | T9, T13 | the AC-13 test passes by polling within 5 s |
| T17 | [Count database round trips for every command and publish the latency figures](./t17-round-trips-and-latency.md) | tests | T7, T9, T12 | five round-trip tests exist (add, discontinue, place, confirm, cancel) and each fails on a third round trip |
| T18 | [Rewrite AGENTS.md and the rule files to describe the two modules](./t18-rewrite-rule-files.md) | docs | T9, T13, T15 | each of the eight override points is present in the file the SAD names for it |
| T19 | [Write the Catalog and Orders READMEs and mark the old spec superseded](./t19-module-readmes.md) | docs | T9, T13 | each README has the accepted-costs section with all four costs |
| T20 | [Fail the build when a retired term reappears](./t20-retired-terms-search-test.md) | tests | T13, T15, T18, T19 | the test passes on the repository after T10, T12, T13, T15, T18 and T19 |
| T21 | [Dispatch domain events after the commit even when the caller has gone](./t21-dispatch-outlives-the-caller.md) | infra | — | A test cancels the token between the save and the dispatch and the handler still runs with a token that is not cancelled; the Catalog's handler implements IDomainEventHandler. |
| T22 | [Run each module-event handler in a scope of its own](./t22-one-scope-per-event-handler.md) | infra | — | A handler that cannot be built and a scoped service that throws on disposal each log one failure, and the next handler and the next event still run; the stop test waits on a signal and not on a timer. |
| T23 | [Keep the 4xx status of a request the server refuses to read](./t23-keep-the-status-of-a-refused-request.md) | ports | — | A BadHttpRequestException with status 413 answers 413 with the fixed text and logs no error; every other exception still answers 500; ADR-0004 records the exception. |
| T24 | [Answer 400 to a missing price, a missing product, a null line and a NUL character](./t24-refuse-malformed-input.md) | app | — | Each of the four inputs answers 400 and stores nothing; an explicit price of 0 is still accepted. |
| T25 | [Run the tests when AGENTS.md or a rule file changes](./t25-build-on-a-rule-file-change.md) | infra | — | The classifier answers code=true and generator=false for AGENTS.md and .claude/rules/*, and verify-change-classifier.sh asserts it. |
| T26 | [Prove that a refused request makes no database round trip](./t26-refused-requests-read-nothing.md) | tests | — | A page out of bounds and an order with no lines each count zero round trips; RoundTripCounter also counts synchronous commands. |
| T27 | [Pin the price snapshot across the modules and the Catalog's published contract](./t27-catalog-price-and-contract-tests.md) | tests | T24 | A host test reads each line's real Catalog price and reads it again after the product row changes; Catalog tests pin the JSON field names and compare the published strings with openapi.yaml. |
| T28 | [Catch every spelling of a retired term and correct the kernel example](./t28-widen-the-retired-terms-search.md) | tests | — | The search fails on each spelling the review names and passes on the repository; the IFeatureGatedRequest example shows no caller reference. |
| T29 | [Correct the documents and comments the code outgrew](./t29-correct-the-documents-the-code-outgrew.md) | docs | T21, T22, T23, T24, T25, T26, T27, T28 | Each statement the review names matches the code, and a search of the repository finds no second copy of it. |
| T30 | [Run the tests when a build input is renamed to a prose path](./t30-count-both-paths-of-a-rename.md) | infra | — | The changed-path list holds the old and the new path of a rename, and verify-change-classifier.sh runs the workflow's own command over a renamed AGENTS.md to prove it. |
| T31 | [Refuse a missing moment and a NUL character in the generator's sample](./t31-sample-refuses-malformed-input.md) | app | — | In a generated module, a request without placedOn and a name with a NUL character each answer 400, and a test covers each. |
| T32 | [Catch the close spellings of a retired term](./t32-catch-close-spellings-of-a-retired-term.md) | tests | — | The search fails on each spelling the review names and passes on the repository. |
| T33 | [Read script output without a pipe in the generator's verify scripts](./t33-make-the-verify-scripts-deterministic.md) | infra | T30 | No verify script pipes into grep -q, and all eight scripts pass. |
| T34 | [Correct the documents and comments the second review names](./t34-correct-what-the-second-review-found.md) | docs | T30, T31, T32, T33 | Each statement the review names matches the code, and a search of the repository finds no second copy of it outside the frozen task files. |
| T35 | [Read the sample's moment from TimeProvider instead of the request](./t35-sample-reads-the-time-from-the-system.md) | app | — | In a generated module, the request and the command carry no moment, the handler stores the time TimeProvider gives, and a test proves it. |
| T36 | [Read the host file without a pipe in the generator](./t36-generator-reads-the-host-file-without-a-pipe.md) | infra | — | create-module.sh pipes nothing into grep -q, still refuses a module that only the host file names, and all eight verify scripts pass. |
| T37 | [Publish the full model-binding answers in the contract](./t37-publish-the-full-model-binding-answers.md) | docs | — | The productId example and the messages for a missing name and a missing lines match what the service answers. |

T21 to T29 resolve the findings of [the review of 2026-12-22](../_review/review-2026-12-22.md).
T30 to T34 resolve the findings of [the second review](../_review/review-2026-12-22-2.md).
T35 to T37 resolve the findings of [the third review](../_review/review-2026-12-22-3.md).

## Decisions this breakdown made

- **Two type names are fixed** (`sad.md` §11 asked `tasks` to fix them). The domain event is
  `ProductDiscontinued` in `Catalog.Domain.Events`, as every other domain event is named. The
  module event is `ProductDiscontinuedModuleEvent` in `Catalog.Contracts`. The service contract is
  `IProductCatalog` and its answer is `ProductVerdict`.
- **The kernel deletion is one task with the Orders handlers** (T3). Deleting the dispatch result
  breaks the three handlers and rule R7 at compile time, so they cannot be separate commits.
- **The Orders initial migration is generated twice.** T10 removes three mapped things and T12
  adds the price. Each task must leave a model that matches its migration, so each regenerates
  the one `InitialCreate`. The end state is one migration, as ADR-0012 requires.
- **The staged SQL is compared, not promoted.** This repository migrates with EF Core, so T5 and
  T12 generate the migration and compare it with the staged pair (`data-model.md`, header note).

## Risks / Hard rules

- **Database round trips per command ≤ 2**, counted before the commit (`spec.md` §6). T17 fails
  the build on a third.
- **No exception text in a response** (`sad.md` §11, risk row 2). T2 tests it.
- **No log entry carries an event's content or a request payload** (`sad.md` §8).
- **A handler never derives from a handler base class** (`spec.md` §1). T11 copies the steps.
- **Orders references `Catalog.Contracts` and nothing else of the Catalog; the Catalog references
  nothing of Orders; `Catalog.Contracts` has zero project references** (`spec.md` §6, ADR-0003).
- **`[AllowAnonymous]` is never added to make a test pass.** The opt-outs are three and recorded.
- **Tests never assert the order of the HTTP answer and the reaction** (`sad.md` §11, risk row 8).
- **Between T3 and T15 the generator's sample does not compile**, because it uses the deleted
  kernel types. The solution build is unaffected; the generator's scripts are red until T15.
- **The retired-terms test (T20) is last.** It is red until every earlier task is merged.
- **Before `implement` starts:** commit or discard the uncommitted Orders handler edits and the
  staged deletion of the handler base class (`sad.md` §11).
- **Owner action, not a task:** correct the wording «after the publishing request has answered»
  in `spec.md` §1, AC-13b and §8 before `review` (`sad.md` §11, risk row 5). The task files quote
  the current wording verbatim.
- **No employer, vendor, product or internal-path name** in code, comments, commits or documents.
