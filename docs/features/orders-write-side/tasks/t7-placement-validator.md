---
id: T7
title: "Validate the placement request's shape and ranges"
layer: "app"
deps: ["T3"]
blocks: ["T8"]
acs: ["AC-02", "AC-02b", "AC-03"]
files_hint: ["src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Orders", "src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "M"
status: "todo"
step: ""
---
# T7 — Validate the placement request's shape and ranges

## Place in the sequence

- **Blocked by:** T3 — Model the order aggregate · **Blocks:** T8 — Place an order retry-safely · **Wave:** 2.
- **Lane:** own lane. It writes the command and its validator; T8 writes the handler beside them.

## Why (user story)

> **As a** calling service
> **I want** to place an order with the lines it should contain
> **So that** the order is recorded and I receive the identifier I can act on afterwards
>
> — `spec.md §4, US-01, verbatim` · full text: [spec.md](../spec.md)

This task writes the command and the validator that refuses a malformed placement **before** the handler runs, so a bad request never reaches the database.

## Inlined context

> Shape and range in a FluentValidation validator run by `ValidationBehavior` — reference length, quantity bounds, line count, product identifier shape, duplicate product. Business rules as guard predicates on the aggregate. Uniqueness in the database, as a unique index. A query takes no validator.
>
> — `sad.md §8, Validation layering row, verbatim` · full text: [sad.md](../sad.md)

> The numbers are bounds, not business rules. 64 characters holds any reference a calling service is likely to mint, 10,000 and 100 lines bound one request without bounding any real order, and a GUID is the shape every identifier in this repository already takes.
>
> — `spec.md §5, AC-02 rationale, verbatim` · full text: [spec.md](../spec.md)

> Every stored order therefore holds at most one line per product. That is what lets AC-04 compare a retry against the stored order as a plain product-to-quantity match.
>
> — `spec.md §5, AC-02b rationale, abridged` · full text: [spec.md](../spec.md)

> `alt` the pass found anything wrong → one refusal carrying every failure the pass found — each wrong field, what that field must be, and any repeated product by name.
>
> — `sad.md §6, flow 3, abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** FluentValidation guards shape. It is not an authorization check: a valid request is not the same as an allowed one. Validators are for commands. A query takes no validator.
>
> — `.claude/rules/security.md and system-design.md, abridged`

> **Hard rule:** `ApiController.Problem(...)` maps only `errors[0]` unless **every** error is a validation error. All-validation errors fold into a `ValidationProblemDetails`, so a validator reporting several failures at once renders correctly — a handler returning several does not.
>
> — `sad.md §11, risk row, abridged` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

- `POST /api/v1/orders` → `400 ValidationProblemDetails`. Request fields this task validates: `reference` (`minLength: 1`, `maxLength: 64`), `lines` (`minItems: 1`, `maxItems: 100`), `lines[].productId` (`format: uuid`), `lines[].quantity` (`minimum: 1`, `maximum: 10000`).
- `errors` is keyed by the failing property path, which is what `ValidationBehavior` produces from the validator — see `ValidationBehavior.cs:40`.

— `contracts/openapi.yaml, operationId placeOrder + ValidationFailed, abridged` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-02 — US-01 — error, invalid input

> **Given** an authenticated calling service
> **When** it places an order whose caller reference is blank or longer than 64 characters, whose
> order lines carry a quantity that is not a whole number between 1 and 10,000, whose order lines
> name a product identifier that is not a GUID, or which carries more than 100 order lines
> **Then** the system blocks the placement, records no order, and tells the calling service which
> field is wrong and what the field must be
>
> — `spec.md §5, AC-02, verbatim` · full text: [spec.md](../spec.md)

### AC-02b — US-01 — error, one product named on two lines

> **Given** an authenticated calling service
> **When** it places an order naming the same product on more than one order line
> **Then** the system blocks the placement, records no order, and tells the calling service which
> product is repeated
>
> — `spec.md §5, AC-02b, verbatim` · full text: [spec.md](../spec.md)

### AC-03 — US-01 — domain invariant, an order needs at least one line

> **Given** an authenticated calling service
> **When** it places an order carrying no order lines
> **Then** the system blocks the placement, records no order, and tells the calling service that an
> order needs at least one order line
>
> — `spec.md §5, AC-03, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Rewrite `PlaceOrderCommand` as a positional record carrying the reference and the lines — no `PlacedOn`, the moment is the system's (AC-01) — `…Orders.Application/Orders/PlaceOrderCommand.cs`
- [ ] Write `PlaceOrderCommandValidator` with every rule above in **one pass**, so all failures are reported together — same folder
- [ ] Add the duplicate-product rule over the whole line collection — same file
- [ ] Unit-test each rule at its boundary: 0, 1, 64, 65 characters; 0, 1, 10000, 10001 quantity; 0, 1, 100, 101 lines

## Edge cases

| Case | Behaviour |
|---|---|
| Two fields wrong at once | Both reported in one answer. The validator does not stop at the first failure |
| No lines at all | The validator refuses it (`minItems: 1`), and the factory refuses it again (T3). Both hold AC-03 — the validator for the message, the aggregate for the invariant |
| One product on three lines | Refused, naming the repeated product |
| A `productId` that is a well-formed GUID naming nothing | **Accepted.** Shape is all the validator checks; AC-11 forbids resolving it |

## Definition of Done

- [ ] Every bound in AC-02 is asserted at its boundary by a unit test
- [ ] A unit test asserts a request with two wrong fields reports both
- [ ] A unit test asserts the duplicate-product rule names the repeated product
- [ ] The command carries no caller-supplied timestamp
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
