# API sync report — orders-write-side — 2026-11-28

> **Revised 2026-11-30.** `spec.md` AC-10 was inverted: the example requires no authentication, so
> every Orders endpoint carries `[AllowAnonymous]`. The contract lost its global `security`
> requirement, its `BearerAuth` scheme, the `Unauthenticated` response and all four `401`s. Finding
> 2 — the BearerAuth deviation — is gone with them. The re-validation below was rerun after that.

**Contract:** [`openapi.yaml`](./openapi.yaml) · OpenAPI 3.1 · 4 operations.
**Interface kind:** HTTP/REST, from `sad.md` frontmatter `target_surfaces: [backend-service]` —
read, not re-derived. **Size:** L (full surface). **Route:** full.
**Inputs found:** `data-model.md` ✓ · `sad.md` §6 (8 flows) ✓ · `spec.md` §4/§5 ✓ · 6 Accepted ADRs ✓ ·
`CONTEXT.md` ✓. Nothing missing; the derivation is narrowed by nothing.

**No `events.md`.** The feature has no async wire surface. Its domain events are in-process and
dispatched inside the request (ADR-0001); integration events are roadmap step 5, and `sad.md` §8
marks them N/A here. No endpoint takes an `Idempotency-Key`: placement is made retry-safe by the
natural business key instead (ADR-0002), which is the §6 flow-1 behaviour the contract documents on
`placeOrder`.

## Operations

| Operation | Method + path | User story | Acceptance criteria |
|---|---|---|---|
| `placeOrder` | `POST /api/v1/orders` | US-01, US-02 | AC-01, AC-02, AC-02b, AC-03, AC-04, AC-04b, AC-04c, AC-11, AC-13b |
| `getOrder` | `GET /api/v1/orders/{id}` | US-04 | AC-08, AC-09 |
| `confirmOrder` | `POST /api/v1/orders/{id}/confirm` | US-03 | AC-05, AC-06, AC-06b, AC-07 |
| `cancelOrder` | `POST /api/v1/orders/{id}/cancel` | US-03 | AC-05b, AC-06, AC-06b, AC-07 |

## Field origins

| Operation.field | Origin | Confidence |
|---|---|---|
| `placeOrder.reference` | `data-model.md` → `orders.Reference` `varchar(64)` NOT NULL UNIQUE | high |
| `placeOrder.lines[]` | `data-model.md` → `orders.order_lines` | high |
| `placeOrder.lines[].productId` | `data-model.md` → `order_lines.ProductId` `uuid`, PK part | high |
| `placeOrder.lines[].quantity` | `data-model.md` → `order_lines.Quantity` `integer`; bounds 1…10,000 from spec AC-02 | high |
| `placeOrder` → `maxItems: 100` | `spec.md` AC-02 (no column; a request bound) | high |
| `placeOrder` → `minItems: 1` | `spec.md` AC-03, enforced by the factory | high |
| `placeOrderResponse.id` | `data-model.md` → `orders.Id` `uuid` PK, GUID v7 | high |
| `getOrder.id` (path) | same column | high |
| `orderResponse.reference` | `orders.Reference` | high |
| `orderResponse.status` | `orders.Status` `integer` → **string enum on the wire** (see finding 4) | high |
| `orderResponse.placedOn` | `orders.PlacedOn` `timestamptz` | high |
| `orderResponse.followUpPending` | `orders.FollowUpPending` `boolean` | high |
| `orderResponse.lines[]` | `order_lines` | high |
| `problemDetails.code` | `sad.md` §8 error catalog | high |
| `problemDetails.*` (type/title/status/detail/instance) | RFC 7807, as `ApiController` renders it | high |
| `validationProblemDetails.errors` | `ValidationBehavior.cs:40` — keyed by FluentValidation `PropertyName` | high |

**No field was invented.** Every request and response property traces to a column, an acceptance
criterion, or the shared kernel's own rendering code.

## Forward drift check

| # | Check | Result |
|---|---|---|
| 1 | endpoint ↔ model | ✓ Four operations over two tables. No operation touches a column the model lacks; no column is unreachable except `xmin`, which is deliberately never exposed (ADR-0003) |
| 2 | error code ↔ catalog | ✓ **after finding 1 was fixed upstream.** All five codes now exist in `sad.md` §8 |
| 3 | validation ↔ constraint | ✓ `maxLength: 64` = `varchar(64)`; `minimum/maximum` = AC-02's bounds; `minItems: 1` = AC-03; `maxItems: 100` = AC-02; `format: uuid` = `uuid` |
| 4 | OpenAPI ↔ sequence | ✓ Every `alt`/`else` branch in §6 flows 1, 2, 3, 4, 5 and 6 has a response. See the branch map below |

### Branch map — §6 `alt`/`else` → response

| §6 flow | Branch | Response |
|---|---|---|
| 1 | reference exists, same contents | `201` with the first identifier |
| 1 | reference exists, different contents | `409 Orders.ReferenceAlreadyUsed` |
| 1 | another attempt took the reference in between | `201`, same identifier — invisible to the caller |
| 1 | the insert commits | `201` |
| 2 | a handler failed after the commit | `500 Orders.FollowUpIncomplete` |
| 2 | the owed work now succeeds / still fails | `201` on a retry / `500` again |
| 3 | shape or range wrong, repeated product, no lines | `400` with the three examples |
| 4 | no such order | `404 Orders.OrderNotFound` |
| 4 | state forbids the move | `409 Orders.StateTransitionNotAllowed` |
| 4 | move allowed; handler failed after commit | `204`; see finding 5 |
| 5 | version still current / moved on | `204` / `409 Orders.OrderChangedConcurrently` |
| 6 | no such order / the order exists | `404` / `200` |

## Back-feed coverage cross-check

Every operation maps to a §4 user story and at least one AC (table above). Every AC maps to an
operation or is explicitly outside the contract:

| AC | Where |
|---|---|
| AC-01, AC-02, AC-02b, AC-03, AC-04, AC-04b, AC-04c, AC-11, AC-13b | `placeOrder` |
| AC-05, AC-05b, AC-06, AC-06b, AC-07 | `confirmOrder`, `cancelOrder` |
| AC-08, AC-09 | `getOrder` |
| AC-10 | **the absence of any `security` requirement**, plus the statement in `info.description` that the API is unauthenticated by decision. After the inversion there is no refusal to describe |
| AC-12 | **not a contract concern** — it asks that the finished module teach the repository's conventions. Checked by review |
| AC-13 | **not a wire surface** — the dispatcher is in-process (ADR-0001); `Orders.FollowUpIncomplete` is the only part a caller ever sees |
| AC-14 | **not a wire surface** — the migration pass is a start mode, not an endpoint |

**No sequence gap found.** Every error response the contract needs is shown by a §6 branch — which
is what the six flows added in the `sequences` stage were for. There is no authorization response
left to show: AC-10 is now an opening note on flow 3, not a branch, because an endpoint that refuses
nobody has no refusal path to draw.

## Findings

**1 — core, FIXED UPSTREAM. The error catalog was one code short.**
`sad.md` §8 named four codes; §6 flow 2's post-commit failure path had none, so the contract needed
a fifth. Resolved by your decision: `FollowUpIncomplete` was added to §8's error-handling row, with
a sentence saying where it came from. The catalog and the contract now agree before anyone writes
`OrderErrors`. **Check 2 passes because of this fix, not in spite of it.**

**2 — WITHDRAWN 2026-11-30. The `BearerAuth` deviation no longer exists.**
This finding recorded the contract declaring a bearer scheme against `security.md`'s statement that
the skeleton chooses none. AC-10 removed authentication from the example entirely, so the contract
now declares **no** security scheme and no `security` requirement at all. There is nothing left to
reconcile. The deviation that replaced it is a different one, and it lives in `sad.md` §11: both
`security.md` and `AGENTS.md` describe the generated example endpoint as the *one* `[AllowAnonymous]`
opt-out, deleted with the sample — wording that AC-10 outdates. T11 carries the fix to both files.

**3 — accepted deviation. The error envelope is RFC 7807, not `{code, message, details?}`.**
This pipeline's default envelope is not what the service emits. `ApiController` renders
`ProblemDetails` with the module's code in the `code` extension, and a module maps no status code of
its own (`AGENTS.md`; `.claude/rules/csharp.md`). The repo convention wins, as the skill's own ADR
override allows. Error codes keep module-prefixed PascalCase (`Orders.OrderNotFound`) rather than
the neutral `module.error_name`, so they match the catalog member names and the PascalCase property
paths FluentValidation already produces.

**4 — implementation note. `status` is an integer column and a string on the wire.**
`orders.Status` stores EF Core's default enum mapping, `integer`. `OrderResponse.status` is
`placed | confirmed | cancelled`. Deliberate — a wire contract should not leak a storage ordinal —
but it is **not free**: the query's projection must map it, or the host must register
`JsonStringEnumConverter`. Whoever implements `GetOrderQueryHandler` has to do one of the two.

**5 — open, low. A transition whose handler fails after the commit.**
AC-13b writes `followUpPending` on the **placement** path only, and `confirmOrder` / `cancelOrder`
return `204` once their move commits. §6 flow 4 draws the handler-failure branch and answers it with
"failure, naming the move as stored but its follow-up work incomplete" — but no acceptance criterion
covers it, and the order carries no mark for it. The contract therefore does not give it a response.
**Owner: `specify`** — it needs an AC, or an explicit statement that a transition's post-commit
handler failure is out of scope for v1. Due before implementation, not before this contract.

**6 — expected forward drift. The sample's wire contract disagrees.**
`shared/ModularMonolith.Contracts/Orders/Requests/PlaceOrderRequest.cs` carries `(string Reference,
DateTimeOffset PlacedOn)`. The contract drops `PlacedOn` — AC-01 makes the moment the system's own,
never the caller's — and adds `lines`. `PlaceOrderResponse(Guid Id)` already matches. Expected: the
feature replaces the sample.

**7 — assumption, stated. A retry answers `201`, not `200`.**
AC-04 says a retry is "invisible to the calling service in every case but one", and that one is
AC-13b. A different status code would make every retry visible. So both a first placement and a
matching retry answer `201` with a `Location`. If the intent was for a caller to be able to tell,
this is the line to change.

## Lint

`pyyaml` is not installed and the sandbox has no network, so `spectral lint` did not run. The
contract was validated with the system Ruby's YAML parser instead: it parses as YAML, declares
`openapi: 3.1.0`, exposes the four operations above, and **every `$ref` resolves** — no dangling
reference. Worth wiring `spectral` into the repository's check target; nothing does API linting today.

**Next stage:** `/sdd:tasks orders-write-side`. `screens` is N/A — `target_surfaces` declares no UI
surface.

## Re-synced at the `review` gate, 2026-11-30

Three wire outcomes changed after this report was written. The contract carries all three; this
section records why, so the next drift check starts from the truth.

| Route | Added | Why |
|---|---|---|
| `POST /orders/{id}/confirm`, `POST /orders/{id}/cancel` | `500 Orders.TransitionFollowUpIncomplete` | AC-13 ¶2 and §6 flow 4 both say a transition reports failure when a post-commit handler failed; the handlers answered 204 and the contract had followed the code. It is a **separate code** from `Orders.FollowUpIncomplete` because the advice differs: a placement is retry-safe and its description says to send the same request again, while AC-06 refuses a repeated transition, so this one promises no retry |
| `POST /orders` | `409 Orders.OrderChangedConcurrently` | Both writes of the unfinished-follow-up fact carry the order's concurrency token, and a rival moving the row first used to escape as an unmapped 500. Two situations now answer 409 and the route's description separates them: a **retry** whose mark could not be cleared after the owed work succeeded, and a **first placement** whose mark could not be written at all after a bounded re-apply lost every attempt. Only the first is recoverable by sending the placement again |
| the `code` enum | `Orders.TransitionFollowUpIncomplete` | The enum lists the codes a `ProblemDetails` can carry in its `code` extension. `Orders.DuplicateProduct` is **not** among them and should not be: no route can emit it. The validator refuses a repeated product before the handler runs, so the factory guard that returns this code is defence in depth with no wire surface. Were it ever to render, `ApiController.ValidationProblem` keys `errors` by the error's **code**, not by the failing property — the property-keyed shape exampled under `ValidationFailed` is what `ValidationBehavior` produces, which is a different path. The catalog holds it because AC-02b's construction guard on the factory returns it, which `.claude/rules/system-design.md` asks for; that guard is defence in depth with no wire surface, because the validator answers first |

The catalog therefore holds **seven** entries, not the five this report's finding 1 reconciled.
`OrderErrorsTests` pins the count and the `Orders.<Name>` shape of each.
