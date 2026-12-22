# API sync report — example-modules-catalog-orders — 2026-12-22

**Contract:** [`openapi.yaml`](./openapi.yaml) · OpenAPI 3.1 · 8 operations.
**Events:** [`events.md`](./events.md) · 1 module event.
**Interface kind:** HTTP/REST, from `sad.md` frontmatter `target_surfaces: [backend-service]`.
The kind was read, not re-derived. **Size:** L (full surface). **Route:** full.
**Inputs found:** `data-model.md` ✓ · `sad.md` §6 (9 flows) ✓ · `spec.md` §4/§5 ✓ · 15 Accepted
ADRs ✓ · `CONTEXT.md` ✓. Nothing is missing.

**Result:** the four forward checks pass. The back-feed check found no gap in the acceptance
criteria and one gap upstream: `sad.md` names no code for the fixed `500` answer (finding 2).
This stage made two mapping decisions that no upstream artifact makes (findings 1 and 2). Review
both before `tasks`.

## Operations

| Operation | Method + path | User story | Acceptance criteria |
|---|---|---|---|
| `addProduct` | `POST /api/v1/products` | US-01 | AC-01, AC-02 |
| `listProducts` | `GET /api/v1/products` | US-03 | AC-05, AC-05b |
| `getProduct` | `GET /api/v1/products/{id}` | US-03 | AC-05, AC-05b |
| `discontinueProduct` | `POST /api/v1/products/{id}/discontinue` | US-02, US-07 | AC-04, AC-04b, AC-04c, AC-13, AC-13b, AC-16 |
| `placeOrder` | `POST /api/v1/orders` | US-04 | AC-06, AC-07, AC-08 |
| `getOrder` | `GET /api/v1/orders/{id}` | US-06 | AC-12, AC-12b |
| `confirmOrder` | `POST /api/v1/orders/{id}/confirm` | US-05 | AC-09, AC-10, AC-11 |
| `cancelOrder` | `POST /api/v1/orders/{id}/cancel` | US-05 | AC-09, AC-10, AC-11 |

## Field origins

| Operation.field | Origin | Confidence |
|---|---|---|
| `addProduct.name` | `data-model.md` → `products.Name` `varchar(200)` NOT NULL; 1…200 and not blank from AC-02 | high |
| `addProduct.price` | `data-model.md` → `products.Price` `numeric` NOT NULL; not negative from AC-02 | high |
| `addProductResponse.id` | `data-model.md` → `products.Id` `uuid` PK, GUID v7 | high |
| `getProduct.id` (path), `discontinueProduct.id` (path) | `products.Id` | high |
| `productResponse.id` | `products.Id` | high |
| `productResponse.name` | `products.Name` | high |
| `productResponse.price` | `products.Price` | high |
| `productResponse.status` | `products.Status` `integer` → string enum on the wire (finding 5) | high |
| `listProducts.page` (query) | `spec.md` AC-05, AC-05b; ADR-0015. No column; a request bound | high |
| `listProducts.pageSize` (query) | `spec.md` AC-05 (default 20), AC-05b (1…100); ADR-0015. No column | high |
| `productPageResponse.items[]` | `catalog.products` rows, ordered through `IX_products_Name_Id` | high |
| `productPageResponse.total` | `spec.md` AC-05 "the total number of products"; the count access pattern in `data-model.md`. No column | medium |
| `placeOrder.lines[]` | `data-model.md` → `orders.order_lines` | high |
| `placeOrder.lines[].productId` | `order_lines.ProductId` `uuid`, PK part | high |
| `placeOrder.lines[].quantity` | `order_lines.Quantity` `integer`; 1…10,000 from AC-07 | high |
| `placeOrder` → `minItems: 1`, `maxItems: 100` | `spec.md` AC-07. No column; a request bound | high |
| `placeOrderResponse.id` | `data-model.md` → `orders.Id` `uuid` PK, GUID v7 | high |
| `getOrder.id`, `confirmOrder.id`, `cancelOrder.id` (path) | `orders.Id` | high |
| `orderResponse.id` | `orders.Id` | high |
| `orderResponse.status` | `orders.Status` `integer` → string enum on the wire (finding 5) | high |
| `orderResponse.placedOn` | `orders.PlacedOn` `timestamptz` | high |
| `orderResponse.lines[].productId` | `order_lines.ProductId` | high |
| `orderResponse.lines[].quantity` | `order_lines.Quantity` | high |
| `orderResponse.lines[].price` | `order_lines.Price` `numeric` NOT NULL, the price snapshot (ADR-0011) | high |
| `productsCannotBeOrdered.products[].productId` | `order_lines.ProductId` as the caller sent it; AC-08 | medium |
| `productsCannotBeOrdered.products[].reason` | ADR-0001, the verdict: not held, or discontinued. No column (finding 1) | medium |
| `problemDetails.code` | the `OrderErrors` catalog for two codes; proposed for four (check 2) | medium |
| `problemDetails.*` (type, title, status, detail, instance) | RFC 7807, as `ApiController` renders it | high |
| `validationProblemDetails.errors` | the shared `ValidationBehavior`, keyed by the FluentValidation property name | high |
| `events.md` → `ProductId` | `products.Id`; `sad.md` §6, the reaction, message 1 | high |

**No field was invented.** Every property traces to a column, an acceptance criterion, an ADR, or
the shared kernel's own rendering code. The three `medium` rows have no column by design.

**Columns with no request field, on purpose:** `products.Id`, `products.Status`, `orders.Id`,
`orders.PlacedOn`, `orders.Status` and `order_lines.Price`. The system sets each one. No caller
sends them.

## Forward drift check

| # | Check | Result |
|---|---|---|
| 1 | endpoint ↔ model *(core)* | ✓ Eight operations over three tables. No operation touches a column that the model lacks. Every column is reachable by a read |
| 2 | error code ↔ repo *(core)* | ✓ with four proposed codes. See the table below |
| 3 | validation ↔ constraint *(core)* | ✓ `maxLength: 200` = `varchar(200)`. `format: uuid` = `uuid`. `date-time` = `timestamptz`. `minimum`/`maximum` on quantity = AC-07. `minItems`/`maxItems` = AC-07. `pageSize` 1…100 = AC-05b. `price minimum: 0` = AC-02. The database holds no CHECK, so the validator is the only guard for the ranges (`data-model.md`) |
| 4 | OpenAPI ↔ sequence *(supporting)* | ✓ Every `alt`/`else` branch of the seven HTTP flows has a response. See the branch map below |

### Error codes — check 2

The repository's form is one static catalog per module, with codes shaped `<Module>.<Name>`
(`src/Modules/Orders/…Orders.Domain/Errors/OrderErrors.cs`).

| Code | Status | In the repository today? |
|---|---|---|
| `Orders.OrderNotFound` | 404 | Yes, `OrderErrors.OrderNotFound` |
| `Orders.StateTransitionNotAllowed` | 409 | Yes, `OrderErrors.StateTransitionNotAllowed` |
| `Orders.ProductsCannotBeOrdered` | 409 | No. Proposed here (finding 1) |
| `Catalog.ProductNotFound` | 404 | No. The Catalog module does not exist yet. Proposed here |
| `Catalog.ProductAlreadyDiscontinued` | 409 | No. Same reason. Proposed here |
| `Server.UnexpectedFailure` | 500, and 413 for a body over the size limit | No. `sad.md` says "a fixed code" and names none (finding 2) |

The four proposed codes are the contract's proposal. `implement` adds them to the catalogs, and
`/sdd:api example-modules-catalog-orders --reconcile` then confirms them.

**Codes that leave the contract:** `Orders.ReferenceAlreadyUsed`, `Orders.OrderChangedConcurrently`,
`Orders.FollowUpIncomplete` and `Orders.TransitionFollowUpIncomplete`. ADR-0005, ADR-0006 and
ADR-0007 delete what they report. `implement` removes them from `OrderErrors`.

### Branch map — §6 `alt`/`else` → response

| §6 flow | Branch | Response |
|---|---|---|
| Critical flow 1 | the order has an invalid shape | `placeOrder` `400` |
| Critical flow 1 | a product is not held or is discontinued | `placeOrder` `409 Orders.ProductsCannotBeOrdered` |
| Critical flow 1 | every product can be ordered | `placeOrder` `201` |
| Critical flow 2 | the product is not held | `discontinueProduct` `404 Catalog.ProductNotFound` |
| Critical flow 2 | the product is already discontinued | `discontinueProduct` `409 Catalog.ProductAlreadyDiscontinued` |
| Critical flow 2 | the publishing handler fails | `discontinueProduct` `500 Server.UnexpectedFailure` |
| Critical flow 2 | the publishing handler succeeds | `discontinueProduct` `204` |
| Critical flow 2 | the reaction fails or succeeds | No HTTP response. `events.md` |
| Add a product | the name or the price is wrong | `addProduct` `400` |
| Add a product | the shape is valid | `addProduct` `201` |
| Browse the catalog, part 1 | the catalog does not hold the product | `getProduct` `404 Catalog.ProductNotFound` |
| Browse the catalog, part 1 | the catalog holds the product | `getProduct` `200` |
| Browse the catalog, part 2 | the page number or the page size is out of bounds | `listProducts` `400` |
| Browse the catalog, part 2 | the shape is valid | `listProducts` `200` |
| Confirm or cancel an order | the module does not hold the order | `404 Orders.OrderNotFound` |
| Confirm or cancel an order | the order is already confirmed or cancelled | `409 Orders.StateTransitionNotAllowed` |
| Confirm or cancel an order | the order is open | `204` |
| Read an order back | the module does not hold the order | `getOrder` `404 Orders.OrderNotFound` |
| Read an order back | the module holds the order | `getOrder` `200` |
| The reaction | the event is lost, or delivered; the reaction fails, or succeeds | No HTTP response. `events.md` |
| A domain-event handler fails | every handler succeeds / a handler fails | the command's normal answer / `500 Server.UnexpectedFailure` |
| Run the migration pass | — | No endpoint. The migration pass is a start mode of the host |

## Back-feed coverage cross-check

Every operation maps to a §4 user story and at least one criterion (the table above). Every
criterion maps to an operation, or is outside the contract for a stated reason:

| Criterion | Where |
|---|---|
| AC-01, AC-02 | `addProduct` |
| AC-04, AC-04b, AC-04c | `discontinueProduct` |
| AC-05, AC-05b | `getProduct`, `listProducts` |
| AC-06, AC-07, AC-08 | `placeOrder` |
| AC-09, AC-10, AC-11 | `confirmOrder`, `cancelOrder` |
| AC-12, AC-12b | `getOrder` |
| AC-13, AC-13b | `events.md`, and the description of `discontinueProduct`. The reaction has no HTTP response |
| AC-14 | The contract declares no `security` requirement and no security scheme. `info.description` states the decision |
| AC-16 | `discontinueProduct` `500`, and the shared `UnexpectedFailure` response |
| AC-15, AC-16b, AC-17, AC-18 | Not a wire surface. They are statements about the source code, the boundary suite and the generator |
| AC-19 | Not a wire surface. The migration pass is a start mode, not an endpoint |

**No acceptance-criterion gap.** **One sequence gap:** finding 2.

## Findings

**1 — decision made here, please review. How AC-08 reaches the caller.**
AC-08 asks for every refused product, each with its own reason. No upstream artifact says how the
wire carries that. The contract answers `409` with one code, `Orders.ProductsCannotBeOrdered`, and
a `products` extension that lists `{productId, reason}` with `reason` = `notHeld` or
`discontinued`.

- *Why this shape:* the handler returns one catalog error with metadata, and `ApiController`
  already copies metadata into `ProblemDetails` extensions. No shared-kernel change is needed.
  The caller reads structured data and parses no message text.
- *The alternative:* one validation error for each refused product, which renders as `400` with
  messages keyed by error code. It needs no metadata, but the caller must read each product
  identifier out of a sentence, and a business refusal then looks like a shape error.
- *Cost for `implement`:* the `reason` value must be mapped to a string in the handler or the
  catalog helper, because the host registers no `JsonStringEnumConverter`.

**2 — open, low. `sad.md` names no code for the fixed `500` answer.**
`sad.md` §4, §6 and §8 and ADR-0004 say "a fixed code" and give no value. The contract proposes
`Server.UnexpectedFailure`. The prefix is not a module name, because the code comes from the
shared handler for unhandled exceptions. **Owner: `tasks`**, which already fixes other type names
(`sad.md` §11). **Due:** before the contract is final, so before `implement` starts.

**3 — accepted deviations from the pipeline defaults, each by a repository rule or an ADR.**

| Default | The contract | Why |
|---|---|---|
| Error envelope `{code, message, details?}` | RFC 7807 `ProblemDetails` with a `code` extension | `ApiController` renders it; `AGENTS.md` (Errors). Precedent: `orders-write-side` |
| Codes shaped `module.error_name` | `Orders.OrderNotFound` | The codes match the catalog's member names. Precedent: `orders-write-side` |
| `BearerAuth` global | No security scheme at all | AC-14, ADR-0014; the skeleton chooses no scheme (`security.md`) |
| Cursor pagination, `{items, has_next, has_prev, next_cursor}` | `page` and `pageSize`, `{items, total}` | ADR-0015, AC-05 |
| `Idempotency-Key` on a mutating flow with an asynchronous actor | None on `discontinueProduct`, none on `placeOrder` | ADR-0006 and `spec.md` §3 make retry safety a non-goal. A repeated discontinuation answers `409` and publishes nothing |
| Event name `module.action.vN` with an envelope, a retry count and a dead-letter channel | A plain record with one field, at most once, no retry, no dead-letter | ADR-0002, ADR-0003. `events.md` marks each deviation |

**4 — expected forward drift. The tracked wire contract disagrees.**
`shared/ModularMonolith.Contracts/Orders/` still carries `Reference` on `PlaceOrderRequest` and
`OrderResponse`, and `FollowUpPending` on `OrderResponse`. `OrderLineResponse` has no `Price`.
The folder `shared/ModularMonolith.Contracts/Catalog/` does not exist. This is expected: the
feature replaces these types. `tasks` should plan four Catalog types (`AddProductRequest`,
`AddProductResponse`, `ProductResponse`, `ProductPageResponse`) and the three Orders changes.

**5 — implementation notes. Three places where the wire differs from the storage.**

- `products.Status` and `orders.Status` are `integer` columns and lowercase strings on the wire.
  The query handler maps them, as `GetOrderQueryHandler.ToWire` does today.
- `price` is a JSON number with no bound on its decimal places, because the column is an
  unconstrained `numeric`. A caller must parse it as a decimal.
- The routes use the `{id:guid}` constraint today. A path identifier that is not a GUID matches no
  route, so the host answers `404` without a module error code. No §6 flow draws this branch and
  the contract gives it no response.

**6 — assumption, stated. `info.version` is 2.0.0.**
The contract for `orders-write-side` is version 1.0.0. This contract removes fields from
`placeOrder` and `getOrder`, which breaks a caller of version 1. If the two documents should be
versioned apart, change this one line.

**7 — assumption, stated. The Catalog's route is `/api/v1/products`.**
The Orders controller uses `api/v1/[controller]`. The same template with a `ProductsController`
gives `/api/v1/products`. `sad.md` names no route.

## Lint

`spectral lint` ran through `npx @stoplight/spectral-cli` with the `spectral:oas` ruleset:
**0 errors, 1 warning.** The warning is `info-contact`. It is accepted, because this repository
carries no contact, employer or vendor information. A separate script confirmed that all 21
`$ref` values resolve. Nothing in the repository lints the contract yet; adding `spectral` to the
check target is worth a task.

**Next stage:** `/sdd:screens example-modules-catalog-orders`. The route is `full`, so no stage is
skipped. `target_surfaces` declares no UI surface, so `screens` will find nothing to draw.
