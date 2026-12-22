---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
---

# Spec — example-modules-catalog-orders

> **Glossary:** [CONTEXT](./CONTEXT.md)
> **Reference module / docs / channels used:** `AGENTS.md`, `.claude/rules/system-design.md`,
> `.claude/rules/security.md`, `docs/roadmap.md`, `docs/features/orders-write-side/spec.md`, the
> Orders module under `src/Modules/Orders/`, the generator's sample under
> `.template/module/content/`, and an existing production service built on this same layering
> (its aggregates, its command handlers and its module contracts).

## 1. Context

The Orders module is the worked example a module author copies, and it is harder to read than the
production code it was modelled on. Placing an order takes a handler of 197 lines. Three quarters
of that is not placement: it is recovery from a lost race on the caller reference, a mark on the
order that follow-up work is owed, and a re-raise of an event a failed handler lost. Every command
handler must ask the save whether a follow-up failed, and every transition handler catches a
concurrency failure. A module author who copies this module copies machinery most services never
need, and learns less about the two things a modular monolith exists to show: a domain model that
is easy to read, and one module talking to another.

The trigger is the owner's review of the merged write side on 2026-12-22. Three findings came out
of it. The follow-up report and the concurrency catch do not belong in an example. The domain is
too difficult for what it teaches. And the module boundary, which the roadmap deferred to a later
step built on a broker, should be shown now with the two mechanisms the production service
actually uses between modules: a service contract and an in-process event. Only one module exists
today, so the boundary rules of this repository are enforced over a boundary nobody has crossed.

**The committed approach.** Replace the example with two modules that depend in one direction.
The Catalog owns products. Orders owns orders and depends on the Catalog through the Catalog's
contracts only. Placing an order calls the Catalog's service contract to check each product and
take its price snapshot. Discontinuing a product publishes a module event, and Orders reacts by
cancelling its open orders that carry that product. Aggregates follow the production shape: a
factory that returns the aggregate and checks nothing, and transition methods that either make the
move or return the reason. Every handler is a flat handler that stores its change with one plain
save. The follow-up machinery, the caller reference with its retry recovery, and the concurrency
token are deleted. Every endpoint of both modules is open to an unauthenticated caller, as the
Orders example already is.

**Decided by the owner on 2026-12-22, and not to be re-opened in later stages:**

- Catalog and Orders is the domain. An Inventory module with stock reservation was rejected: it
  needs events in both directions and is harder to read.
- Modules talk through a service contract or a module event. Integration events, an outbox and a
  broker are for service-to-service messaging and are not built here.
- A module event carries a plain name, such as *product discontinued*, and lives in the
  publishing module's contracts.
- A handler never derives from a handler base class. Repeating steps in two handlers is accepted.
- Four costs are accepted for simplicity. A domain-event handler that fails makes the request
  report failure after the change is stored, and nothing retries it. Two moves racing on one
  order can both be stored. A module event not yet delivered when the process stops is lost. And
  an order placed while its product is being discontinued can miss the Orders module's reaction
  and stay open, as an open order can be confirmed before the reaction reaches it — nothing
  re-checks the Catalog and nothing sweeps afterwards (accepted in `clarify` on 2026-12-22). A
  service where an order for a product that can no longer be sold costs money must not copy this.

**Assumptions ledger (easy depth — each can be vetoed before `design`):**

- Assumed: feature size = L, route = full — because the change adds a module, changes the shared
  kernel, the generator, the wire contract, `AGENTS.md` and five rule files (`system-design.md`,
  `security.md`, `testing.md`, `database.md`, `performance.md`).
- Confirmed by the owner on 2026-12-22 (`clarify`): a product price is a plain decimal amount
  that is not negative, and that is the only rule on it — no largest price and no rule on decimal
  places. No currency is stored or shown; the currency is a fact of the deployment, because
  multi-currency teaches nothing about module boundaries. A product's price is set when the
  product is added and never changes (§3). A product name is 1 to 200 characters and two
  products may share one, because the identifier is the product's identity. An order holds at
  most 100 lines and at most 10,000 units on a line, as the Orders example does today.
- Assumed: discontinuing a discontinued product is refused, not ignored — because a transition
  method that refuses is the convention the example exists to show.
- Confirmed by the owner on 2026-12-22 (`clarify`): the publishing request does not wait
  for a module event's reaction, and no order between the answer and the reaction is guaranteed.
  So when the Orders module's reaction to a module event fails, the Catalog's change stands, the
  calling service is still told it succeeded, and the failure is logged and not retried — a reaction that fails is the same loss as an event lost
  when the process stops, by another route.
- Assumed: a confirmed order is left untouched when one of its products is discontinued — because
  confirmed is final.
- Assumed: placing the same order twice creates two orders — a direct consequence of deleting the
  caller reference. Decided by the owner on 2026-12-22 (`clarify`): the rule that a retried
  command must be safe to repeat leaves the rule files together with its worked example, and so
  does every mention of the concurrency token. The rule files describe what the two modules show
  and nothing else.
- Assumed: the Orders module's existing migrations are replaced, not extended — because no
  deployed database exists and a history of deleted columns teaches nothing.
- Assumed: `orders-write-side/spec.md` is marked superseded when this feature merges.

## 2. Goals

- A module author can read any command handler of either module from top to bottom and see the
  whole use case, with no base class to open and no recovery path to follow.
- The module boundary is demonstrated in both forms the skeleton supports in process: one
  synchronous call through a service contract and one reaction to a module event.
- The boundary rules of this repository are enforced over a boundary that is actually crossed,
  in one direction only.
- The shared kernel, the generator's sample and the rule files describe the same simple shape the
  two modules show, so nothing a module author reads contradicts what they copy.

## 3. Non-goals

- **Service-to-service messaging.** No broker, no outbox and no idempotent consumer are built,
  because module-to-module traffic stays in process. A later roadmap step keeps that work, renamed to
  service-to-service messaging (§8, question 1).
- **Safety when two moves race on one order.** The concurrency token is removed, because the
  production service this skeleton follows accepts the same risk and the token's handling was one
  of the two things that made the example hard to read.
- **Retry-safe placement.** The caller reference and its recovery are removed, because they were
  three quarters of the placement handler; a service that needs it adds a unique business key.
- **Guaranteed delivery of a module event.** The event bus stores nothing, because a stored
  event is the outbox this feature does not build.
- **Stock, reservation and payment.** The Catalog holds no stock, because reservation needs
  events in both directions and a compensating flow.
- **Changing a product's price.** The Catalog offers no price change, because it adds a command
  and an invariant that teach nothing about module boundaries (cut in `clarify` on 2026-12-22).
  An order line still carries a price snapshot, taken through the service contract.
- **Authentication and authorization.** Neither module reads a caller identity, because the
  skeleton chooses no scheme and an example nobody can call teaches nothing.

## 4. User stories

### US-01: Add a product to the catalog

**As a** calling service
**I want** to add a product with a name and a price
**So that** orders can be placed for it

### US-02: Discontinue a product

**As a** calling service
**I want** to discontinue a product
**So that** the catalog reflects what can be sold

### US-03: Browse the catalog

**As a** calling service
**I want** to read one product and list products a page at a time
**So that** I can see what the catalog holds without loading all of it

### US-04: Place an order against the catalog

**As a** calling service
**I want** to place an order for products the catalog holds
**So that** the order records what was bought and at what price

### US-05: Move an order through its lifecycle

**As a** calling service
**I want** to confirm or cancel a placed order
**So that** the order reaches a final state

### US-06: Read an order back

**As a** calling service
**I want** to read one order with its lines
**So that** I can see its state and its prices

### US-07: Open orders follow a discontinued product

**As a** calling service
**I want** open orders for a discontinued product to be cancelled without my asking
**So that** an order that is open when the Orders module reacts does not stay open for something
that can no longer be sold

### US-08: Learn the conventions from two simple modules

**As a** module author
**I want** the example modules to show a readable domain model, a flat handler and both ways one
module reaches another
**So that** I can copy them into my own module without copying machinery I do not need

### US-09: Maintain a smaller shared kernel

**As a** skeleton maintainer
**I want** the follow-up machinery removed and the event bus added
**So that** the shared kernel, the generator's sample and the rule files describe one simple
shape

### US-10: Apply both modules' schemas before traffic

**As an** operator
**I want** the migration pass to prepare the Catalog and the Orders schemas
**So that** the service starts against a database that matches both modules

## 5. Acceptance criteria

**Reading "records".** Where a criterion says the system *records* that something happened, the
aggregate raises a domain event for it and nothing more is required — no handler, no log entry
and no stored row — unless a criterion names one. AC-13 names the only one: the Catalog handler
that turns "a product was discontinued" into the module event.

### AC-01 (US-01) — happy path, adding a product

**Given** a calling service holding a product name and a price
**When** it adds the product
**Then** the system stores an active product, answers with the new product's identifier, and
records that a product was added. A name another product already carries is accepted

### AC-02 (US-01) — error, an invalid product

**Given** a calling service submitting a product with a blank name, a name longer than 200
characters, a name that carries a NUL character, no price, or a negative price
**When** it adds the product
**Then** the system stores nothing and tells the calling service which field is wrong and what it
must be

### AC-04 (US-02) — happy path, discontinuing a product

**Given** an active product
**When** the calling service discontinues it
**Then** the system stores the product as discontinued and records that it was discontinued

### AC-04b (US-02) — domain invariant, discontinued is final

**Given** a discontinued product
**When** the calling service discontinues it again
**Then** the system changes nothing and tells the calling service that the product is already
discontinued

### AC-04c (US-02) — error, discontinuing a product that does not exist

**Given** a calling service naming a product the Catalog does not hold
**When** it discontinues that product
**Then** the system tells the calling service that the product was not found

### AC-05 (US-03) — happy path, reading and listing products

**Given** a catalog holding more products than one page, some active and some discontinued
**When** the calling service reads one product, or lists products naming a page number and a page
size
**Then** the system shows that product with its product status, or shows that page together with
the total number of products. The list holds active and discontinued products alike, each with
its product status, ordered by name and then by product identifier, so two products that share a
name keep their places. A calling service that names no page size gets 20 products, and a page
number past the last page shows no products and the same total

### AC-05b (US-03) — error, a product that does not exist or a page out of bounds

**Given** a calling service naming a product the catalog does not hold, or asking for a page
number below one, or for a page size below one or above 100
**When** it reads or lists
**Then** the system tells the calling service that the product was not found, or what a page
number or a page size must be, and reads nothing else

### AC-06 (US-04) — happy path, placing an order

**Given** active products in the catalog
**When** the calling service places an order naming those products with a quantity for each
**Then** the system stores a placed order whose every line carries the product's price at that
moment, answers with the new order's identifier, and records that an order was placed

### AC-07 (US-04) — error, an invalid order

**Given** a calling service submitting an order with no lines, more than 100 lines, a null line, a
line that names no product, a quantity below one or above 10,000, or one product named on two lines
**When** it places the order
**Then** the system stores nothing and tells the calling service which part is wrong and what it
must be

### AC-08 (US-04) — cross-context, the catalog decides what can be ordered

**Given** an order naming one or more products the Catalog does not hold, or products the Catalog
has discontinued
**When** the calling service places the order
**Then** the system stores nothing and tells the calling service every product that cannot be
ordered, each with its own reason — the Catalog does not hold it, or the Catalog has discontinued
it; the two reasons are distinct. Orders learned this by asking the Catalog once, about all the
order's products together, through its service contract and in no other way

### AC-09 (US-05) — happy path, confirming or cancelling an order

**Given** an open order
**When** the calling service confirms it, or cancels it
**Then** the system stores the order as confirmed, or as cancelled, and records the move

### AC-10 (US-05) — domain invariant, confirmed and cancelled are final

**Given** an order that is confirmed or cancelled
**When** the calling service confirms it or cancels it
**Then** the system changes nothing and tells the calling service that the order cannot make that
move from its current state

### AC-11 (US-05) — error, acting on an order that does not exist

**Given** a calling service naming an order the module does not hold
**When** it confirms or cancels that order
**Then** the system tells the calling service that the order was not found

### AC-12 (US-06) — happy path, reading an order back

**Given** a stored order
**When** the calling service reads it
**Then** the system shows its state, when it was placed, and each line with its product, its
quantity and its price snapshot

### AC-12b (US-06) — error, reading an order that does not exist

**Given** a calling service naming an order the module does not hold
**When** it reads that order
**Then** the system tells the calling service that the order was not found

### AC-13 (US-07) — cross-context, open orders follow a discontinued product

**Given** four orders — two open orders carrying a product, a confirmed order carrying the same
product, and an open order that does not carry it
**When** the calling service discontinues that product
**Then** within the time §6 sets, both of the first two orders are cancelled and each records the
move, the other two are unchanged, and the Catalog did this without knowing that Orders exists: a
domain-event handler in the Catalog turned the recorded fact into a module event and handed it to
the event bus. An order placed while the product was being discontinued can miss the reaction and
stay open, and an open order can be confirmed before the reaction reaches it; the owner accepted
both (§1)

### AC-13b (US-07) — domain invariant, the Catalog's change does not wait for Orders

**Given** a product carried by open orders
**When** the calling service discontinues it and the Orders module's reaction fails or the
process stops before the reaction runs
**Then** the product is still discontinued, the calling service was told the discontinuation
succeeded, every one of the open orders stays open, the failure is logged, and nothing repairs
them later. The reaction cancels all the open orders that carry the product with one plain save,
or none of them. The
owner accepted both losses: the publishing request does not wait for the reaction to a module
event, so neither a reaction that fails nor a process that stops can reach the calling
service

### AC-14 (US-01) — authorization, none by decision

**Given** a calling service that presents no credentials
**When** it uses any capability of the Catalog or of Orders
**Then** the system serves it exactly as it serves any other caller, because both example modules
opt out of authentication by a recorded decision; and a module capability that does not opt out
still refuses an unauthenticated caller, because the skeleton's closed default is unchanged

### AC-15 (US-08) — the modules teach the simple shape

**Given** a module author reading either example module
**When** they open any command handler and the aggregate it changes
**Then** they find the whole use case in one method with no handler base class, one plain save,
no report of failed follow-up work and no handling of a concurrency failure. One step lives
outside the command handler, and it is stated rather than hidden: discontinuing a product stores
the change in the handler, and a domain-event handler beside it publishes the module event. The
aggregate is
built through one factory and changed only through transition methods; and the conventions table
in the repository's rule set names where each of these is shown

### AC-16 (US-09) — a failing domain-event handler fails the request

**Given** a command whose change raises a domain event, and a handler for that event that fails
**When** the calling service issues the command
**Then** the change stays stored, the calling service is told the request failed, the failure is
logged with the event's name and no personal data, and nothing delivers the event again. The
first handler that fails stops the rest: a handler or an event still waiting behind it does not
run. The calling service learns that the request failed and is given no business reason, and the
command handler holds no code for this case (decided in `clarify` on 2026-12-22; it reverses the
skeleton's earlier choice to run every handler, and `design` records that). The
Catalog handler that publishes the module event is such a handler: when it fails, the product
stays discontinued, the request reports failure, and Orders is never told

### AC-16b (US-09) — the follow-up machinery is gone everywhere

**Given** the repository after this feature
**When** a skeleton maintainer searches the modules, the shared kernel, the generator's sample
and the rule files
**Then** they find no follow-up report on the save, no dispatch result, no follow-up mark, no
re-raise, no caller reference and no concurrency token, and the boundary rule that required a
handler to take the dispatch result is removed together with its test. The rule files no longer
contradict the modules: they describe a factory that checks nothing, a transition method whose
reason the handler returns, a service contract or a module event between modules, and integration
events for service-to-service messaging only. The same search covers the rule files literally:
`AGENTS.md`, `system-design.md`, `security.md`, `testing.md`, `database.md` and `performance.md`
no longer mention a concurrency token, a handler for its failure, a caller reference, or a rule
that a retried command must be safe to repeat

### AC-17 (US-09) — cross-context, the boundary is crossed in one direction and checked

**Given** the two example modules
**When** the boundary suite runs
**Then** it passes while Orders depends on the Catalog's contracts only, and it fails if Orders
reaches any other part of the Catalog. It also holds a rule over every module present, not over
this pair alone: the dependencies modules take on each other's contracts form no cycle. So it
fails if the Catalog depends on any part of Orders, its contracts included, and it fails for any
two modules that reference each other. Two modules that must talk both ways use a module event
for one direction

### AC-18 (US-09) — the generated module shows the same shape

**Given** a skeleton maintainer generating a new module
**When** the generator finishes
**Then** the sample it wrote builds, its handler is a flat handler with one plain save, its
aggregate uses a factory and a transition method, and the generator's own verification scripts
pass

### AC-19 (US-10) — both schemas travel with their modules

**Given** an empty database
**When** the operator runs the migration pass
**Then** the platform's tables are prepared first, then the Catalog's and the Orders module's
tables each in the module's own schema with its own migration history. Reverting is not the
operator's step and this feature gives the operator no procedure for it: a skeleton maintainer
checks that reverting a module's migrations removes that module's own tables, while the module's
schema and its migration history may remain

## 6. Non-functional requirements

The skeleton serves no production traffic, so every target names a measurement that runs in this
repository. The latency figures are published and do not fail the automated build, as in
`orders-write-side`, and neither does the suite duration; the other rows fail it. Two measurements do not exist in the form this
feature needs and are **built or changed as part of it**: the migration script generates its own
two modules in a scratch copy and never sees the tracked ones, and the automated build tests the
whole solution in one job rather than per module.

| Aspect | Target | Measurement |
|---|---|---|
| Latency p95, placing an order | ≤ 200 ms | the host's test suite against a container-backed database, because placement includes the Catalog's real read; 20 warm-up requests, then 200 measured. Published; a miss does not fail the build |
| Latency p95, reading one order or one product | ≤ 100 ms | the same suite and the same counts. Published; a miss does not fail the build |
| Latency p95, listing one page of 50 products from 10,000 | ≤ 150 ms | the same suite and the same counts. Published; a miss does not fail the build. 10,000 products is the bound this example is measured at: the list is asked for by page number, and a catalog much larger than that should read by the last product seen instead, as `performance.md` says |
| Database round trips per command | ≤ 2 for every command of either module | a test counting the round trips one command makes before its commit, as the existing counter does — one per database command, however many statements it carries, so an order and its lines stored together are one. For placement: one read through the Catalog's service contract and one write. Work after the commit — a domain-event handler, and the Orders module's reaction to a module event — falls outside the budget. It fails on a third round trip |
| Largest page a caller may ask for | 100 products | a test asking for 101 and asserting the refusal |
| Time for open orders to follow a discontinued product | ≤ 5 s | an integration test that discontinues a product and waits for the open order to be cancelled |
| Boundary direction | 0 references from the Catalog to Orders; 0 references from Orders to the Catalog outside its contracts; 0 cycles among the contract dependencies of every module present | the boundary suite, with a deliberately broken fixture for each direction and one for two modules that reference each other's contracts |
| Availability | 0 new external dependencies | the readiness probe's dependency count is unchanged by this feature |
| Migration reversibility | 0 failures over 1 apply-and-revert cycle against a real server | each module's own migration test in its integration suite, applying and reverting the tracked migrations (the Orders one exists today and is rewritten; the Catalog one is built here). `.template/module/verify/verify-migration.sh` keeps covering generated modules |
| Test suite duration | ≤ 3 minutes for each module's own tests, read from the per-suite durations the automated build's single test job already prints | a person reviews the figure; it does not fail the build, because no per-module job exists |

## 6.1 Security / privacy

- **Data classification:** internal. Product names, prices, product identifiers, quantities and
  timestamps; none of it is confidential or regulated.
- **Personal data touched:** none. Neither module stores a name, an address, a contact detail, a
  payment detail or a caller identity.
- **AuthZ/AuthN impact:** none, by decision (AC-14). Every capability of both example modules is
  open to an unauthenticated caller. The shared closed default is unchanged for anything that
  does not opt out. The recorded opt-outs become three: the Catalog example, the Orders example
  and the generator's sample. The rule files that say "those two are the whole of it" are
  corrected in the same change. **The example must not be deployed where it can be reached.**
- **Abuse cases:**
  - **Discontinuing products without permission:** possible by design. Anyone who reaches the
    service can do it, and discontinuing cancels every open order for the product. Accepted for the example; a real service closes it together with choosing a scheme.
  - **Acting on an order placed by a different caller:** possible by design. Orders model no owner.
  - **Listing the whole catalog in one request:** refused. A page is bounded at 100 products.
  - **Placing orders in bulk to exhaust storage:** nothing bounds the rate. Accepted, as in
    `orders-write-side`: a rate limit is a deployment's decision about its own callers.
  - **Forged product identifiers:** refused at placement (AC-08). This closes a gap the previous
    example accepted, where an order could name a product that did not exist.
  - **Injection through the product name:** the name is bounded at 200 characters, stored as data and
    never used to build a query, a path or a sort order.
- **Security review:** Required. The feature adds a second set of unauthenticated endpoints, and
  it widens the list of recorded opt-outs. A reviewer confirms that the decision is stated where
  a module author reads it and that the closed default is untouched.

## 7. Metrics / KPIs

Every measure counts something in the repository, because the skeleton has no users.

- **Length of the placement handler** — baseline: 197 lines. Target: ≤ 60 lines when this feature
  merges.
- **Source files that mention the follow-up machinery or the concurrency failure** — baseline: 19
  files under `src/`, `shared/` and `.template/`, tests excluded. Target: 0 when this feature
  merges.
- **Module boundaries crossed by an example** — baseline: 0, with one module. Target: 2 when this
  feature merges — one service contract call and one module event.
- **Conventions with a worked instance** — baseline: 5 of the 5 that `orders-write-side` listed.
  This feature retires two (the retry-safe command and the transition safe under a race),
  replaces one (the guard predicate becomes the transition method) and keeps two (the aggregate
  owning a child collection, and a domain event reaching a handler). Target: 6 of 6 of the new
  list when this feature merges — a factory, a transition method a handler returns from, an
  aggregate owning a child collection, a domain event reaching a handler (the Catalog handler that
  publishes the module event when a product is discontinued), a service contract call, and a
  module event reaching another module.
- **Acceptance criteria covered by a test that fails when the rule is removed** — baseline: not
  applicable. Target: every criterion in §5 before the feature is called done.

## 8. Open questions

- [x] Does roadmap step 5 stay as the asynchronous boundary, renamed to service-to-service
  messaging, now that modules do not use it? **Resolved 2026-12-22 (`clarify`): yes**, it stays
  and is renamed. `docs/roadmap.md` is updated when this feature ships. — owner: Eugene Potashkin
- [x] Roadmap step 8 planned an Inventory read side with caching. The Catalog takes its paginated
  read; does caching get an example anywhere? **Resolved 2026-12-22 (`clarify`): no**, caching
  leaves the example and step 8 is closed as superseded. `docs/roadmap.md` is updated when this
  feature ships. — owner: Eugene Potashkin
- [x] Does the event bus deliver a module event after the publishing request has answered, or
  before it answers? **Resolved 2026-12-22 (`clarify`): the request does not wait.** Wording
  corrected during `implement`: the reaction runs outside the request, and it can start before the
  answer is sent.
  AC-13, AC-13b and the §6 row "Time for open orders to follow a discontinued product" are
  written for that answer. — owner: Eugene Potashkin
