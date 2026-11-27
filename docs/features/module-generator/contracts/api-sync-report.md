# API sync report — module-generator, 2026-11-27

Two contract forms, because `sad.md` declares two surfaces: `cli` and `backend-service`.

| Surface | Contract | Why |
|---|---|---|
| `cli` | `contracts/cli.md` | The generator's own interface — the feature's primary surface |
| `backend-service` | `contracts/openapi.yaml` | The single operation a generated module ships with |

No `events.md`: no flow in `sad.md` §6 has an asynchronous actor or a retry note, so the feature
has no async surface. No idempotency key is required anywhere for the same reason.

## Field origins

### `contracts/openapi.yaml`

| Operation.field | Origin | Confidence |
|---|---|---|
| `placeOrder.request.reference` | `data-model.md` → `orders.orders.Reference`, `character varying(64)`, not null | high |
| `placeOrder.request.placedOn` | `data-model.md` → `orders.orders.PlacedOn`, `timestamp with time zone`, not null | high |
| `placeOrder.response.id` | `data-model.md` → `orders.orders.Id`, `uuid`, application-generated | high |
| `placeOrder.201` | `sad.md` §6 flow 4, valid branch; spec AC-02 | high |
| `placeOrder.400` | `sad.md` §6 flow 4, validation branch — **added during this stage**, see Findings | high |
| `placeOrder.401` | `sad.md` §6 flow 4, unauthenticated branch; spec AC-12 | high |
| `ProblemDetails.code` | `CLAUDE.md` + `ApiController` — the repository's error convention | high |

### `contracts/cli.md`

| Element | Origin | Confidence |
|---|---|---|
| `<Name>` argument and its rules | spec AC-05 | high |
| `--entity` option | `sad.md` §11 open question; `data-model.md` derivation rule | high |
| Three collision sites | spec AC-06 | high |
| Exit `0` and the success output | spec AC-01, AC-08 | high |
| Exit `2`, `3` | spec AC-05, AC-06 | high |
| Exit `4` and the rollback statement | spec AC-07; `sad.md` §6 flow 1 | high |
| The specific exit-code numbers | **inferred** — no upstream artifact assigns numbers; only "does not report success" is stated | low |
| Elapsed time in the output | spec AC-08; NFR ≤ 30 s | high |

No field in either contract lacks an origin.

## Drift checklist — forward

| Check | Result |
|---|---|
| Endpoint ↔ model | pass — all three fields map to `orders.orders` columns, with types carried across |
| Validation ↔ constraint | pass — `maxLength: 64` matches `character varying(64)`; both required fields are not-null columns |
| OpenAPI ↔ sequence | pass, after the flow-4 amendment below |
| Error code ↔ repository | **flagged** — see Findings |

## Drift checklist — back-feed

| Check | Result |
|---|---|
| Every §5 AC maps to an operation or response | pass — AC-02 and AC-12 to the endpoint, AC-01/05/06/07/08 to the CLI contract; the rest are runtime or non-runtime, per `sad.md` §6 coverage |
| Every operation maps to a user story and an AC | pass — `placeOrder` to US-02 / AC-02, AC-12; the command to US-01, US-03, US-04 |
| Every §6 `alt` branch has a response | pass |
| A response with no §6 branch | **one found and closed** — see Findings |

## Findings

**1. The 400 validation response had no sequence branch, and no AC. Closed by amending flow 4.**
The contract needed a validation-rejection response: the example exists to demonstrate the
conventions, and validation through a pipeline behaviour is one of them. Flow 4 branched only on
whether the caller had an identity, and no acceptance criterion asserts a rejection outcome for
the example. This was a hole upstream rather than a contract error. With the owner's approval,
`sad.md` §6 flow 4 now branches on validation inside the authenticated path, and the §6 coverage
table records AC-04 as partly shown there. The contract was not changed.

**2. Error codes have no catalogue to check against.** `orders.validation_failed` and
`auth.not_authenticated` follow the neutral `module.error_name` convention, but the repository has
no error-code definitions yet — `src/Modules/` is empty and the shared kernel defines none. There
is therefore nothing to verify them against, and nothing yet prevents two modules choosing the
same code. Recorded rather than solved; a catalogue is worth considering when the second module
arrives.

**3. The error envelope departs from this stage's default, deliberately.** The default shape is
`{code, message, details?}`. This repository returns RFC 7807 `ProblemDetails` with the domain
code in a `code` extension, and folds validation failures into `ValidationProblemDetails` —
`CLAUDE.md` states it and `ApiController` implements it. The contract describes what the code
actually returns. A bespoke envelope here would have documented an API the host does not serve.

**4. The exit-code numbers are inferred.** The acceptance criteria require that a failure "does
not report success" and name what went wrong; they assign no numbers. The four codes in
`contracts/cli.md` are this stage's proposal, marked low confidence in the origins table above.
They are worth confirming before the wrapper is written, since scripts will depend on them.

**5. The example contract is a template output, not a stable interface.** `openapi.yaml` describes
what a generated module exposes before its author writes anything, shown for `Orders`. It is
written down so a reviewer can check the generator's output against the design — not so consumers
can integrate against it. The author deletes it.

## Validation

`openapi.yaml` parses as YAML, declares OpenAPI 3.1, carries global `BearerAuth`, has no dangling
or unused `$ref`, uses no 3.0-style `nullable: true`, and every response carries an example with
placeholder data only. `spectral lint docs/features/module-generator/contracts/openapi.yaml` is
worth wiring into the repository's check target; it is not wired today.

Next stage: `tasks module-generator` — `screens` does not apply, since `target_surfaces` declares
no UI surface.
