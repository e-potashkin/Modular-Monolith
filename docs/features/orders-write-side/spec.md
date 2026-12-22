---
status: Superseded
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-11-30"
feature_size: "L"
---

# Spec — orders-write-side

> **Superseded** by [example-modules-catalog-orders](../example-modules-catalog-orders/spec.md).

> **Glossary:** [CONTEXT](./CONTEXT.md)
> **Reference module / docs / channels used:** `AGENTS.md`, `.claude/rules/system-design.md`,
> `.claude/rules/security.md`, `docs/idea-brief.md` (§2 Problem, §5 Out of scope, §7
> Recommendation), `docs/roadmap.md` (step 4, and its edges to steps 5, 6 and 8),
> `docs/architecture-map.md`, `docs/features/module-generator/spec.md`, and the generated sample
> slice under `src/Modules/Orders/`.

## 1. Context

The Orders module exists and teaches almost nothing. The module generator produced it in step 3,
and what it produced is a deliberate sample: one aggregate holding a reference string and a
timestamp, one command, one validator, one endpoint, every file headed
`// SAMPLE: delete this file`. The sample is honest about its own gaps — its own comment states
that two identical requests create two rows and points at the rule it breaks. It was built to
prove the generator wires a module correctly, not to show a module author how to model one. A
module author reading `src/Modules/Orders/` today sees the shape of the layers and no answer to
the questions they actually have: where a business rule lives, what an aggregate owns, what a
retried request does, how a transition survives two callers racing.

The roadmap has carried this work as step 4 since the decomposition pass, and two later steps are
blocked behind it. Step 5 builds the asynchronous module boundary and needs an aggregate that
emits domain events to hang an outbox off. Step 6 judges each cross-cutting capability against a
real module and cannot start while the only module is a sample. The sample is also the module the
generator is verified against, so every day it stays is a day the generator's parity check is
measured against code nobody would copy.

**The committed approach.** Replace the sample with one order aggregate that models enough domain
to answer those questions and no more: an order owning a read-only collection of order lines,
built through a factory, moving through a three-state lifecycle whose every move is a named method
that raises a domain event and is gated by a guard predicate on the aggregate itself. Placing an
order is retry-safe through a natural business key — the caller reference is unique, and a repeat
carrying the same contents yields the same order and reports success, so a calling service that
timed out and retried is not punished for it. A repeat carrying *different* contents under a
reference already used is refused rather than swallowed, because the alternative is a reused
reference silently destroying orders. Every endpoint carries `[AllowAnonymous]`, so the example is
callable in a fresh checkout where no authentication scheme is registered; the shared
`ApiController`'s closed default is untouched and still proven by its own test. One query ships with the write side — fetch one order by its
identifier — because a write side nobody can read back cannot be demonstrated end to end, and
listing, filtering and paging stay with step 8 where they are the point rather than a convenience.
Alongside the module, the shared kernel gains the piece its own rules describe and it has never
had: a dispatcher that hands raised domain events to their handlers after the unit of work
commits.

**The example models no owner, deliberately.** An order belongs to nobody. The module reads no
caller identity, no claim and no user, and it requires no authentication at all. This is a decision
about the *example*, not about what a real order system needs. The reason is that an owner costs
more than it teaches here: the skeleton chooses no authentication scheme, so the only issuer of an
identity in this repository would be a test stand-in, and an ownership rule evidenced only against
a stand-in scheme teaches a pattern nobody can exercise. Requiring authentication the example then
reads nothing from would be ceremony that makes the example uncallable and teaches the same
nothing.
Five conventions remain, each of them exercisable: a guard predicate reached by a handler, an
aggregate owning a child collection, a retry-safe command, a transition safe under concurrency,
and a domain event that reaches a handler. A service built from this skeleton adds ownership
together with the authentication scheme it chooses.

Traceability. The direction comes from `docs/idea-brief.md` §7, where the owner accepted two
example modules with one real boundary between them, and from the roadmap's resolved question on
which domains they model. The constraints are the repository's own: errors are returned, never
thrown (`AGENTS.md`); business-rule knowledge lives on the aggregate as a guard predicate and a
rule spanning two aggregates is a domain event (`.claude/rules/system-design.md`); a command an
external caller can retry must carry a natural unique business key; and `.claude/rules/security.md` states both the
closed-by-default posture the shared controller carries and the rule that every `[AllowAnonymous]`
needs a deliberate human decision behind it — AC-10 is that decision for this example. The brief's §5 constraint that a module owns its
schema and its migrations is preserved unchanged.

Decision override: the in-module domain-event dispatcher is built here rather than in step 5 —
rationale: step 5 owns everything crossing a module boundary, and its first act is to translate a
domain event into an integration event, which presumes a dispatcher that does not exist. Building
the synchronous half here leaves step 5 with one job instead of two. The Orders module
deliberately consumes none of its own events: the dispatcher is proven by the shared kernel's own
tests, so the example module does not grow a handler whose only purpose is to be an example. The
cost is accepted knowingly — a capability no module exercises is a capability whose first real
use finds its gaps — and it is recorded as a risk rather than hidden. This widens the step's blast
radius from one module folder to the shared kernel, so step 4 is no longer parallel-safe with
anything else touching shared code; `design` records the dispatcher as an architecture decision
and the roadmap's execution path is corrected in the same change.

Decision override: **the order has no owner and the module reads no caller identity** — rationale:
the owner's only evidence in this repository would be a test stand-in scheme, and a rule that can
be proven only against a stand-in is a rule a module author cannot copy with confidence. The cost
is accepted and named: the module demonstrates five conventions rather than six, and how an
authorization decision is reached is left to the service that chooses an authentication scheme.

## 2. Goals

- A module author reading the Orders module finds a worked answer to every convention
  `AGENTS.md` states in prose — where a rule lives, what an aggregate owns, what a retried
  request does — and can copy it without copying a known-wrong pattern.
- A calling service can place, confirm, cancel and read back an order through the service, with a
  retried placement yielding one order rather than two.
- The shared kernel dispatches the domain events its abstractions have always declared, so step 5
  inherits a translation point instead of building one.
- No file under `src/` or `shared/` is still marked `// SAMPLE: delete this file`. The marker
  stays where it belongs — in `.template/module/content/`, because the generator's job is to emit
  a sample a module author then deletes.

## 3. Non-goals

- **Publishing anything across a module boundary.** The broker, the outbox dispatcher and the
  idempotent consumer are roadmap step 5; this feature stops at the aggregate raising its events
  and the shared kernel dispatching them in process. One deliberate exception, named rather than
  smuggled: because a handler can fail after the commit, an order records whether its follow-up
  work finished (AC-13b). That marker is the seed of what step 5 grows into an outbox. It is
  accepted here because the alternative is teaching a silently lost side effect, and step 5 is
  expected to replace it rather than build beside it.
- **Listing, filtering, paging or caching orders.** Those are what step 8 exists to demonstrate,
  and duplicating them here would shrink that step below the size its roadmap row claims.
- **Authentication, ownership, caller identity and any authorization decision.** The example
  requires no authenticated caller, reads no claim and no user, and an order belongs to nobody.
  The skeleton declines to choose an authentication scheme or an authorization policy by design,
  so the only identity available here would come from a test stand-in — see §1 ¶4 and AC-10. A
  service built from this skeleton adds ownership alongside the scheme it chooses, and deletes the
  example's `[AllowAnonymous]` with the example.
- **Modelling a product.** A product identifier comes from a context this repository does not
  contain. Resolving it would mean reading another module's tables, which rule 4 forbids, and
  inventing a module for it would double the example's size for no new lesson.
- **Pricing, payment, fulfilment or stock.** An order carries lines and a lifecycle because those
  demonstrate an aggregate boundary and a state rule. Everything else a real order system holds
  is domain nobody reading this skeleton wants to inherit.

## 4. User stories

### US-01: Place an order

**As a** calling service
**I want** to place an order with the lines it should contain
**So that** the order is recorded and I receive the identifier I can act on afterwards

### US-02: Retry a placement without creating a second order

**As a** calling service
**I want** a repeat of a placement I already sent to yield the same order and report success
**So that** a timeout on my side costs me a duplicate order rather than nothing

### US-03: Move an order through its lifecycle

**As a** calling service
**I want** to confirm or cancel an order, and to be refused when the order's own state forbids it
**So that** the order's state is decided by the order's rules rather than by my own bookkeeping

### US-04: Read an order back

**As a** calling service
**I want** to fetch one order by its identifier and see its lines and current state
**So that** I can confirm what was recorded without reading another module's data

### US-05: Learn the conventions from a worked module

**As a** module author
**I want** the Orders module to answer, in code, the questions `AGENTS.md` answers in prose
**So that** I copy a pattern the repository's own rules endorse instead of the sample's
known-wrong one

### US-06: Dispatch domain events after the commit

**As a** skeleton maintainer
**I want** the shared kernel to hand raised domain events to their handlers once the unit of work
has committed
**So that** the abstractions the shared kernel already declares stop being decoration, and step 5
inherits a translation point rather than building one

### US-07: Apply the module's schema before traffic

**As an** operator
**I want** the Orders module's own migrations to travel with the module and run in the migration
pass
**So that** deploying the service needs no knowledge of which modules exist

## 5. Acceptance criteria

### AC-01 (US-01) — happy path

**Given** a calling service
**When** it places an order carrying at least one order line and a caller reference it has not
used before
**Then** the system records the order as placed, with its lines and the moment the system placed
it, and returns the order's identifier to the calling service

The moment is the system's own, never a moment the calling service supplied. A caller-supplied
clock would decide the order of recorded events, which is not the caller's to decide.

The order records no owner. The module reads no claim and no caller identity — see §1 ¶4 and §3.

### AC-02 (US-01) — error, invalid input

**Given** a calling service
**When** it places an order whose caller reference is blank or longer than 64 characters, whose
order lines carry a quantity that is not a whole number between 1 and 10,000, whose order lines
name a product identifier that is not a GUID, or which carries more than 100 order lines
**Then** the system blocks the placement, records no order, and tells the calling service which
field is wrong and what the field must be

The numbers are bounds, not business rules. 64 characters holds any reference a calling service
is likely to mint, 10,000 and 100 lines bound one request without bounding any real order, and a
GUID is the shape every identifier in this repository already takes. A service built from this
skeleton raises any of them with a migration and a validator change.

### AC-02b (US-01) — error, one product named on two lines

**Given** a calling service
**When** it places an order naming the same product on more than one order line
**Then** the system blocks the placement, records no order, and tells the calling service which
product is repeated

Every stored order therefore holds at most one line per product. That is what lets AC-04 compare
a retry against the stored order as a plain product-to-quantity match, with no rule about bags of
repeated lines for two engineers to read differently.

### AC-03 (US-01) — domain invariant, an order needs at least one line

**Given** a calling service
**When** it places an order carrying no order lines
**Then** the system blocks the placement, records no order, and tells the calling service that an
order needs at least one order line

### AC-04 (US-02) — happy path, a retried placement is retry-safe

**Given** a calling service that already placed an order with a given caller reference
**When** it places an order again with that same caller reference, and the order it sends holds
the same lines and quantities as the one already recorded
**Then** the system records no second order, reports success, and returns the identifier of the
order it recorded the first time — unless the first attempt left follow-up work unfinished, in
which case AC-13b applies instead

Two orders hold the same lines when they name the same products in the same quantities. The
sequence the lines arrive in does not matter. AC-02b refuses a placement naming one product
twice, so each side of this comparison holds at most one line per product.

A retry is invisible to the calling service in every case but one: when the first attempt stored
the order and then failed partway through its follow-up work. AC-13b carves that exception, and
it is the only one.

### AC-04c (US-02) — error, a reference reused for a different order

**Given** a calling service that already placed an order with a given caller reference
**When** it places an order with that same caller reference but different lines or quantities
**Then** the system records no second order, refuses the placement, and tells the calling service
that this reference already names a different order

### AC-04b (US-02) — concurrent retries still yield one order

**Given** a calling service whose first attempt has not yet completed
**When** a second attempt carrying the same caller reference arrives at the same time
**Then** exactly one order exists for that reference afterwards, and both attempts return the same
identifier — reporting success, unless the attempt that stored the order has already recorded that
its follow-up work is unfinished, in which case AC-13b applies to the losing attempt too

AC-04 carves that one exception and it reaches here as well. Answering the loser success for an
order whose follow-up never ran tells the calling service to stop retrying, and the owed work is
then lost for good — so the loser is told what the winner would have been told.

**"Has already recorded" is the whole of the promise, deliberately.** The loser learns of owed work
by reading the stored order, and the storing attempt writes that fact only after its handlers have
run. A loser whose read lands in between sees a healthy order and reports success. Nothing is lost
when that happens — the fact is still written, and the calling service's own retry meets it — so
closing the window would buy a stronger criterion at the cost of making the losing attempt wait on
the winning one. The criterion promises what the system guarantees rather than what it usually
does.

### AC-05 (US-03) — happy path, confirming an order

**Given** a calling service and a placed order
**When** it confirms that order
**Then** the system records the order as confirmed and confirms the change to the calling service

### AC-05b (US-03) — happy path, cancelling a placed order

**Given** a calling service and a placed order
**When** it cancels that order
**Then** the system records the order as cancelled and confirms the change to the calling service

### AC-06 (US-03) — domain invariant, the lifecycle has no way back

**Given** an order that is already confirmed, and a calling service
**When** the calling service attempts to cancel the order
**Then** the system blocks the change, leaves the order confirmed, and tells the calling service
that a confirmed order can no longer be cancelled

Confirmed and cancelled are both final, and every move out of either is blocked the same way. So
is repeating a move already applied: confirming a confirmed order, cancelling a cancelled one,
confirming a cancelled one and cancelling a confirmed one each leave the order as it is and tell
the calling service that the order's state forbids the move. US-02's retry-safety covers placing
an order and nothing else.

### AC-06b (US-03) — domain invariant, two transitions racing on one order

**Given** a placed order and two calling services
**When** one confirms it and the other cancels it at the same time
**Then** exactly one of the two takes effect, the other is told the order changed underneath it
and must be read again, and the order ends in one of the two states rather than in both

A guard predicate the handler asks is only a rule while nothing changes the order between the
asking and the storing. This criterion is what makes the guard true under load rather than only
in a single-threaded test.

The order carries a version the service keeps and the calling service never sees. Confirming and
cancelling carry the order's identifier and nothing else; the loser's store fails because the
version moved on. The accepted cost is that a calling service deciding from a reading it took
long ago still wins when nothing raced, because nothing it sends says which version it decided
about.

### AC-07 (US-03) — error, acting on an order that does not exist

**Given** a calling service
**When** it attempts to confirm or cancel an identifier that names no order
**Then** the system makes no change and tells the calling service that the order was not found

### AC-08 (US-04) — happy path, reading an order back

**Given** a calling service and a recorded order
**When** it fetches that order by its identifier
**Then** the system returns the order's lines as product identifiers and quantities, its caller
reference, its current lifecycle state, the moment the system placed it, and whether its
follow-up work is still unfinished, and changes nothing

The unfinished-follow-up fact is returned because a calling service that met AC-13b's failure
needs some way to watch the order reach a healthy state. That fact bears on the placement path
alone — an order whose follow-up work is unfinished can still be confirmed, cancelled and read.

### AC-09 (US-04) — error, reading an order that does not exist

**Given** a calling service
**When** it fetches an identifier that names no order
**Then** the system tells the calling service that the order was not found, and changes nothing

### AC-10 (US-01) — no authentication and no authorization, by decision

**Given** the service running with no authentication scheme registered
**When** a caller places, confirms, cancels or reads an order
**Then** the system serves the request and performs the action, because every Orders endpoint
carries `[AllowAnonymous]`

**This is the example opting out, not the skeleton changing its mind.** The shared `ApiController`
still carries `[Authorize]`, and an endpoint that inherits it still cannot be satisfied where no
scheme is registered — that posture is unchanged and still proven by a test. What changes is that
the Orders module is an *example*, and an example nobody can call teaches nothing: the skeleton
chooses no authentication scheme, so an endpoint inheriting the closed default is uncallable in a
fresh checkout. Every Orders endpoint therefore opts out, as the generated sample endpoint already
did and for the same reason.

`.claude/rules/security.md` requires a deliberate human decision behind every `[AllowAnonymous]`.
This is that decision, taken by the repository's owner and recorded here. A service built from this
skeleton deletes the attribute together with the example, and its own endpoints inherit the closed
default.

### AC-11 (US-01) — cross-context, identifiers this module does not own

**Given** a calling service placing an order whose order lines name products this
service does not contain
**When** the order is placed
**Then** the system records the order against those identifiers without resolving them, and
without reading any other module's data

The product identifiers are supplied by the calling service and are never checked against
anything. The system cannot tell a real product from an invented one, and does not try: checking
would mean reading another module's tables, which rule 4 forbids. A wrong identifier surfaces in
whatever context owns it.

### AC-12 (US-05) — the module teaches the convention rather than breaking it

**Given** a module author reading the Orders module after this feature ships
**When** they look for the five conventions §7 counts — how a business rule is reached, what the
order owns, what a retried placement does, how a transition stays safe when two callers race, and
how a raised domain event reaches a handler
**Then** they find each one worked through, and no file in the module — nor in the module's
folder of the shared wire contract — still carries the marker that says it is a sample to be
deleted

Four of the five are worked through in the Orders module itself. The fifth — a domain event
reaching a handler — is worked through in the shared kernel, because §1 holds the Orders module
to registering no handler for its own events. The module author finds the aggregate raising the
event here and the dispatcher delivering it there.

The marker remains in the generator's own template content, which is where it belongs: the
generator exists to emit a sample that a module author deletes.

### AC-13 (US-06) — domain events reach their handlers after the commit

**Given** a handler registered for a domain event an aggregate raises
**When** a unit of work that raised that event commits successfully
**Then** the shared kernel hands the event to that handler, and a unit of work that did not
commit hands it to nobody

Every handler registered for the event runs, even after one of them fails. The failures are
collected, and the action the calling service asked for reports failure when any handler failed.
An event a handler raises in turn is not dispatched in the same pass: the dispatcher makes one
pass over the events the committed unit of work raised, and no more.

### AC-13b (US-02) — a handler that fails after the commit is not silently lost

**Given** a calling service placing an order, where the order is stored successfully and a
handler for one of its domain events then fails
**When** the calling service is answered, and later retries the same placement
**Then** the first answer reports failure and names the order as stored but incomplete, the order
carries the fact that its follow-up work is unfinished, and the retry attempts that work again —
reporting success with the identifier recorded the first time once the work finishes, reporting
failure again while it still fails, and reporting a conflict when the work finished but another
request moved the order before the unfinished-follow-up fact could be cleared

The third answer exists because the work really did run. Reporting failure of the kind the second
answer carries would invite a retry that re-runs work already done; reporting success would leave
the order carrying a fact that is no longer true, with nothing to prompt the correction. The
calling service is told the order moved and can read it again — and a further retry clears the
fact, because the work is safe to repeat, which this criterion already requires of it.

**Recording the fact does not itself race.** Writing it is a targeted write that carries no
concurrency token, because the fact asserts that work is owed and nothing a concurrent request
does to the order makes that untrue. So there is no conflict to lose: whatever else is happening
to the order, the fact lands. The only ways it goes unrecorded are the ways any write can fail —
the database unreachable, the process dying between the commit and the write — and those are
infrastructure failures the system reports as such rather than outcomes this criterion carves.

The Orders module registers no handler for its own events, as §1 states. The handler that fails
in this criterion is one the shared kernel's own tests register. The unfinished-follow-up fact is
written by the placement path whenever any handler for that unit of work fails after the commit,
so the rule has a path a test can break without the example module growing a handler whose only
purpose is to be an example.

A retry is therefore always the calling service's right move: it finishes the owed work and
reports success, reports failure and leaves the order for the next attempt, or reports the
conflict above — which the next retry clears, because the order still carries the fact. The work a
handler owes must itself be safe to repeat, because a retry runs it again.

Reporting failure for a request that stored an order is deliberate, and the spec says so plainly:
a failure here does not mean nothing was recorded. The alternative — reporting success and
returning the stored order — would lose the handler's work permanently while the order looked
healthy in every query. Knowing that an order's follow-up work is unfinished means the order
carries that fact. That is a small piece of the shape step 5 builds in full, taken deliberately
and named here rather than discovered there.

### AC-14 (US-07) — the module's schema travels with the module

**Given** an operator running the service's migration pass against a database the Orders module
has never been applied to
**When** the pass runs
**Then** the Orders module's own tables are created in the module's own schema, the platform's
tables are migrated before the module's, and the pass reports what it applied

## 6. Non-functional requirements

This service has no production traffic to measure, so every target below names a measurement that
runs in this repository. Two of them exist today — the migration verification script and the
per-module build job. The rest must be **built as part of this feature**: there is no latency
measurement, no round-trip counter and no throughput smoke test in the repository at present, and
the only smoke test that exists boots the host. A target whose measurement is never built is
decoration, so building each one is part of the work, not a later improvement.

The latency and throughput measurements run on hardware this repository does not control, where
a figure moves for reasons unrelated to the change under test. They publish their figures and do
not fail the automated build; those targets are budgets a person reviews. The round-trip counter
and the two concurrency tests are deterministic, so those do fail the build.

| Aspect | Target | Measurement |
|---|---|---|
| Latency p95, placing an order | ≤ 200 ms | the module's integration suite, against a container-backed database on the automated build's hardware; 20 warm-up requests, then 200 measured. The figure is published; a miss does not fail the build |
| Latency p95, fetching one order | ≤ 100 ms | the same suite, the same hardware, the same 20 warm-up and 200 measured requests. Published; a miss does not fail the build |
| Database round trips per order command | ≤ 2 | a test counting the statements one order command issues inside its own transaction — the check-before-execute read and the write. The commit, and any work a handler does after it, fall outside the budget. It fails on a third statement |
| Throughput | ≥ 50 requests per second per instance for placing an order | a smoke test in the automated build: 10 seconds of warm-up, then 30 seconds measured at a fixed concurrency. The figure is published; a miss does not fail the build |
| Retry safety under concurrency | exactly one order per caller reference, however many attempts arrive at once | a test issuing concurrent identical placements and counting the stored rows |
| Lifecycle safety under concurrency | of two transitions racing on one order, exactly 1 takes effect | a test confirming and cancelling one order at the same time and asserting the loser is refused |
| Availability | 0 new external dependencies | the readiness probe in the shared kernel: the count of dependencies it probes is unchanged by this feature. No availability percentage is set here — the skeleton serves no traffic, so one would be a number with nothing behind it |
| Migration reversibility | 0 failures over 1 apply-and-revert cycle against a real server | `.template/module/verify/verify-migration.sh`, which already runs over every module present (exists today) |
| Module test suite duration | ≤ 3 minutes for the Orders module's own tests | the automated build's per-module job |

## 6.1 Security / privacy

- **Data classification:** internal. An order holds product identifiers, quantities, a
  caller-supplied reference and timestamps; none of it is confidential or regulated, and none of
  it describes a person.
- **Personal data touched:** none. No name, address, contact detail or payment detail is stored,
  and no field is added that could hold one. The order records no owner and no caller identity,
  so there is nothing on it that could identify anyone.
- **AuthZ/AuthN impact:** **none, by decision (AC-10).** Every Orders endpoint carries
  `[AllowAnonymous]`, so **anyone who can reach the service can place, confirm, cancel and read
  any order.** There is no authentication to pass and no authorization decision to make: the
  module reads no claim, no caller identity and no user, and an order belongs to nobody. This is a
  decision about the example, stated in §1 ¶4, §3 and AC-10 — not an oversight, and
  `.claude/rules/security.md` requires exactly such a deliberate decision behind every
  `[AllowAnonymous]`.
  The shared `ApiController` still carries `[Authorize]`, so the skeleton's closed default is
  unchanged for every endpoint that does not opt out, and its test still proves it. A service
  built from this skeleton deletes the example's attribute with the example, and adds ownership
  together with the scheme it chooses — the guard-predicate pattern this module demonstrates on
  the lifecycle is the pattern that ownership rule would follow.
  **The practical consequence is that this example must not be deployed where it can be reached.**
  It is a skeleton's worked example, not a service.
- **Abuse cases:**
  - **Acting on an order placed by a different caller:** possible by design, and now possible
    without authenticating at all — the module models no owner and requires no caller, so anyone
    who reaches the service may confirm, cancel or read any order whose identifier they hold.
    Accepted for the example, and it is the first thing a service built from this skeleton must
    close, together with choosing a scheme.
  - **Probing for orders by identifier:** order identifiers are time-ordered version 7 values
    generated in the application. They are not enumerable — the random part is wide — but they do
    reveal roughly when an order was created to anyone who holds one. That is accepted; no secret
    depends on an identifier.
  - **Oversized or malformed caller reference:** the reference is bounded in length and rejected
    when blank, and it is never used to build a query, a path or a storage key by concatenation.
  - **Placing orders in bulk to exhaust storage:** nothing here bounds how fast a caller may
    place orders, and with AC-10 there is no caller to identify or throttle. Accepted, for the
    same reason the skeleton chooses no authentication scheme: a rate limit is a deployment's
    decision about its own callers, and a limit chosen here would be a number with no traffic
    behind it. A deployment adds its own, alongside the scheme.
  - **Reusing one caller reference to destroy orders:** a caller that derives its reference from
    something not unique would, under a rule that always reports success, lose every order after
    the first and be told each one succeeded. The spec refuses a reused reference carrying
    different contents, so the mistake surfaces at the first collision instead of weeks later.
    Note that the reference is unique across *all* orders, not per caller, so two callers minting
    the same reference collide — a direct consequence of modelling no owner.
  - **Forged product identifiers:** a caller may place an order naming a product that does not
    exist. The module stores it unresolved by design, so the mismatch surfaces in whatever
    context owns it, not here. This is the documented cost of rule 4.
- **Security review:** Required. The feature persists new data behind endpoints that are
  **unauthenticated by decision** and carry no ownership rule. A reviewer should confirm two
  things: that the decision is stated where a module author will read it rather than discovered
  later, and that the shared `ApiController`'s closed default is genuinely untouched, so a module
  author who writes a real endpoint inherits a closed one.

## 7. Metrics / KPIs

This is a skeleton with no users and no traffic, so every measure below counts something in the
repository rather than something a person did. A usage metric here would be invented.

- **Files carrying the sample marker** — baseline: 18 files under `src/` and `shared/` are headed
  `// SAMPLE: delete this file`. Target: 0 when this feature merges. This is the blunt measure of
  whether the sample was replaced or merely added to.
- **Conventions with a worked instance in the Orders module** — baseline: 0 of the five this
  feature is answerable for — a guard predicate reached by a handler, an aggregate owning a child
  collection, a retry-safe command, a transition safe under concurrency, and a domain event that
  reaches a handler. Target: 5 of 5 when this feature merges. The sample demonstrates none of
  them, and says so in its own comments.
- **Roadmap steps unblocked** — baseline: 0. Target: 2 when this feature merges — step 5, which
  needs an aggregate that emits domain events, and step 6, which needs a real module to judge the
  cross-cutting capabilities against.
- **Acceptance criteria covered by a test that fails when the rule is removed** — baseline: not
  applicable, the criteria do not exist yet. Target: every criterion in §5, verified by deleting
  the rule and watching a test go red, before the feature is called done. A criterion whose test
  stays green without its rule is not covered.
- **Orders module test suite duration** — baseline: the sample's suite, measured on the automated
  build the day this feature starts. Target: no more than 3 minutes once the write side replaces
  it, so the example does not become the reason engineers stop running tests locally — a risk the
  idea brief already recorded.

## 8. Open questions

- [x] **Resolved 2026-11-28 at the `design` stage — the default was taken; see
  [ADR-0001](./adr/0001-dispatch-domain-events-from-a-savechanges-interceptor.md), Consequences.**
  The dispatch point stays as decided and roadmap step 5 carries the conflict; if step 5 needs
  atomicity it supersedes ADR-0001 rather than amending it, and the module code barely moves
  because the mechanism lives in the shared kernel. The dispatch point is decided — handlers run after the unit of work commits, as AC-13 states
  and `.claude/rules/system-design.md` already describes. What is open is whether step 5's outbox
  can live with it: an outbox row is normally written inside the same transaction as the change
  it describes, and a handler running after the commit writes it in a second one. If step 5 needs
  atomicity, it reverses the dispatch point this feature teaches. Default now: leave the dispatch
  point as decided and let step 5 carry the conflict. — owner: Tech Lead, due: before `sdd:design`
- [x] **Resolved 2026-11-28 at the `design` stage — the default was taken; see
  [ADR-0005](./adr/0005-carry-order-lines-on-order-placed-only.md).** `OrderPlaced` carries the
  order's lines and quantities; the transition events carry the identifier and the moment.
  What must a domain event carry, given that no module consumes one yet? Step 8's stock
  projection needs the order's lines; the sample's event carries only an identifier and a
  timestamp. Once an event crosses a module boundary its shape is a contract to version, so
  guessing small is expensive. Default now: carry the order's lines and quantities. — owner: Tech
  Lead, due: before `sdd:design`
- [x] **Resolved 2026-11-28 at the `tasks` stage — the default was taken; it is task T15.** `.template/module/verify/verify-parity.sh` asserts that the Orders module is still the
  generator's output, by diffing the template against the tracked module. This feature makes that
  false by design. Default now: retarget the check at the throwaway module the automated build
  already generates on every run, and say in `AGENTS.md` that Orders is no longer the parity
  target. — owner: Eugene Potashkin, due: before `sdd:tasks`

### Deferred at the `review` gate, 2026-11-30

Fourteen findings from `_review/review-2026-11-30.md` were deferred rather than fixed in this
change, each with an owner and the stage it is due by. The nine stage-1 findings that block the
gate, and the ten documentation corrections, go back to `implement` as tasks T17–T22 instead.

**Four of these carry their reviewer's stage-1 label.** They are deferred by an explicit decision,
and the reason is recorded against each: none of them is a behaviour that fails an acceptance
criterion. Two are missing test coverage for a clause whose behaviour is correct today; two are
document wording that overstates what a script or a quality gate covers.

- [ ] **F14 (stage-1) — AC-08's "can still be confirmed, cancelled" clause is untested.** Only the
  "read" third is covered: no test confirms or cancels an order whose `FollowUpPending` is true.
  *Restated 2026-11-30* — this row first cited a single `[Arguments(true)]` test as the evidence,
  and the review replaced that test with two that each run both rows. The gap it pointed at is
  unchanged; only the citation moved. *Deferred because:* the behaviour is correct — nothing
  guards on `FollowUpPending` — so this is a test that would stop a future regression rather than
  one that fails today. — owner: Eugene Potashkin, due: before roadmap step 5
- [ ] **F15 (stage-1) — the second HTTP e2e flow the test plan promises does not exist.** Confirm
  and cancel run over HTTP only with persistence substituted, and against the real database only
  below HTTP, so `sad.md` §6 flow 4 never runs end to end. *Deferred because:* both halves are
  covered, each at its own level; what is missing is the seam between them, and T17 rewrites that
  test file anyway. — owner: Eugene Potashkin, due: before roadmap step 5
- [ ] **F16 (stage-1) — AC-14's "platform first" and "reports what it applied" are never exercised
  with the Orders module present.** The module's migrations are only ever applied directly; the
  host's `-- migrate` pass is tested with no module registered. §6's claim that
  `verify-migration.sh` "already runs over every module present" is wrong — it blanks the tracked
  modules first. *Deferred because:* the module-schema, own-history-table and reversibility halves
  of AC-14 are properly covered; what is wrong is §6's description of which script covers what.
  Fix the §6 wording or add the test. — owner: Eugene Potashkin, due: before roadmap step 5
- [ ] **F17 (stage-1) — the Availability NFR row has no measurement.** `sad.md` QG-6 promises a
  test asserting the readiness-check set is unchanged; nothing asserts it. *Deferred because:* the
  fact itself holds — the diff changes that file by two `using` lines — so the target is met and
  only its measurement is missing, which §6 ¶1 nonetheless calls decoration. — owner: Eugene
  Potashkin, due: before roadmap step 6
- [ ] **F11 — events of a unit of work that never committed survive on the tracked aggregate.**
  `DomainEventDispatchInterceptor` nulls its snapshot on failure but never clears the aggregates'
  events, and has no `TransactionRolledBack` hook, so a later successful save in the same scope
  would dispatch them. No path reaches it today; ADR-0001 names it a live trap for this
  repository. — owner: Tech Lead, due: before roadmap step 5
- [ ] **F12 — one scoped interceptor holds one snapshot for every module context in the scope.**
  `DomainEventDispatchInterceptor.cs:23` with `ModuleDataAccess.cs:30-37`. Harmless while one
  module exists; once two contexts save concurrently in one request scope, the second `Collect`
  overwrites the first's snapshot. `DomainEventDispatchResult` has the same scope-wide shape.
  *Restated 2026-11-30* — a save that can run handlers goes through
  `IUnitOfWork.SaveReportingFollowUpFailureAsync`, which answers on the **delta** rather than the
  absolute count, so another module's failures can no longer be mistaken for this command's. What
  remains open is the snapshot itself. — owner: Tech Lead, due: before roadmap step 5
- [ ] **F13 — a domain-event handler failure is recorded and never logged.** The exception is put
  on the scoped accumulator and nowhere else; the interceptor takes no `ILogger`. — owner: Eugene
  Potashkin, due: before roadmap step 5
- [ ] **F18 — the ≤3-minute module-suite budget names a per-module CI job that does not exist.**
  The build runs the whole solution under a 20-minute timeout; the only per-module job builds a
  generated throwaway. Add a job over `solution-filters/Orders.slnf` or correct §6. — owner:
  Eugene Potashkin, due: before roadmap step 6
- [ ] **F19 — the migration-reversibility row names a script that no longer covers Orders**, and
  the test that does (`OrdersMigrationTests`) asserts only `orders.orders` on the revert, never
  `orders.order_lines`. — owner: Eugene Potashkin, due: before roadmap step 5
- [ ] **F27 — AC-03's error is built at the call site, outside the catalog.** `Order.Place`
  returns code `Order.NoLines`, off the `Orders.*` shape `OrderErrorsTests` pins, so it escapes
  both the catalog and its test. *Restated 2026-11-30* — it now sits directly beside AC-02b's
  duplicate-product guard, which **does** return a catalog value, so one factory shows both
  habits two lines apart. — owner: Eugene Potashkin, due: before roadmap step 5
- [ ] **F28 — two new conventions are half-checked or unchecked.** `CheckFolderLayout` only
  compares the declared namespace to the folder path, so an aggregate back in the project root or
  an error catalog in Application would pass R5. The per-layer global usings in
  `Directory.Build.props` appear in no rule file and have no test. `AGENTS.md` requires a
  convention's test in the same change. — owner: Eugene Potashkin, due: before roadmap step 5
- [ ] **F29 — the sample-marker rule's template half passes on a single surviving marker.**
  `SampleMarkerTests.cs:77-84` asserts only `IsNotEmpty()`, so a template that lost 17 of its 18
  markers still goes green. — owner: Eugene Potashkin, due: before roadmap step 5
- [ ] **F30 — minor.** "ADR-000N" names two different documents from one assembly (a feature ADR
  and a repository ADR) — worst at `ModuleBoundaryRules.cs` (the `ADR-000N` comment, moved by T29), a file that outlives the feature
  folder. Named arguments are missing where two same-typed parameters are passed positionally
  (`OrdersController.cs:81-87`, `GetOrderQueryHandler.cs:40`). Task ids lead four test summaries,
  which `.claude/rules/csharp.md:18` forbids. `FollowUpProbe._calls` is an unsynchronised `List`
  appended from an event handler while its sibling `LogCapture` locks. — owner: Eugene Potashkin,
  due: before roadmap step 5
- [ ] **F33 — the round-trip budget is stated "per order command", but only placement is
  counted.** Nothing measures the confirm or cancel command's trips. — owner: Eugene Potashkin,
  due: before roadmap step 5
