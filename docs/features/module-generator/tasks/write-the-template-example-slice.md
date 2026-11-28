---
id: T6
title: "Write the template's example vertical slice"
layer: "domain"
deps: ["T5"]
blocks: ["T11"]
acs: ["AC-02", "AC-04", "AC-12"]
files_hint: [".template/module/content/"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "done"
step: "COMMIT"
---

# T6 — Write the template's example vertical slice

## Place in the sequence

- **Blocked by:** T5 — Write the template's module skeleton — the five projects and their tests · **Blocks:** T11 — Produce the generated module's initial migration · **Wave:** 3.
- **Lane:** shares `.template/module/` with T5 — serialized.

## Why (user story)

> **As a** module author
> **I want** one command to produce a new module that already builds and runs
> **So that** I spend my first hour on the domain instead of on plumbing
>
> — `spec.md §4, US-01, verbatim` · full text: [spec.md](../spec.md)

Adds the one example that reaches every layer, which is what teaches the conventions.

## Inlined context

> The example aggregate root demonstrates four conventions at once: identity generated in the application rather than by the database, a bounded string sized from a stated limit, a timestamp carrying an offset, and a domain event raised by the aggregate rather than by the handler.
>
> — `data-model.md §Entities, verbatim` · full text: [data-model.md](../data-model.md)

> Every file of the generated example opens with a comment naming it a sample to delete.
>
> — `sad.md §8, verbatim` · full text: [sad.md](../sad.md)

> The generated example is built on the shared base controller, which requires an authenticated caller; the generated module does not opt out.
>
> — `sad.md §6.1 equivalent / §8 Authorization, abridged` · full text: [sad.md](../sad.md)

> **Hard rule:** Handlers return `ErrorOr<T>`; no exceptions for expected failures. Do not map status codes in a module.
>
> — `CLAUDE.md §Conventions, abridged` · full text: [CLAUDE.md](../../../CLAUDE.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

| Column | Type | Constraints | Change |
|---|---|---|---|
| `Id` | `uuid` | PK, application-generated v7 | added |
| `Reference` | `character varying(64)` | NOT NULL | added |
| `PlacedOn` | `timestamp with time zone` | NOT NULL | added |

— `data-model.md §Entities, table orders.orders, verbatim` · full text: [data-model.md](../data-model.md)

## API contract

- `POST /api/v1/orders` → `201` `PlaceOrderResponse` · errors: `400` validation, `401` unauthenticated.
- Request fields this task handles: `reference`, `placedOn`.

— the wire types live in `shared/ModularMonolith.Contracts/<Module>/{Requests,Responses}/`; the
status codes come from `ApiController`. The feature's own contract is [cli.md](../contracts/cli.md).

## Acceptance criteria

### AC-02 — happy path, the module is reachable

> **Given** a module generated as in AC-01, started by its own generated test, which supplies the
> authentication scheme the skeleton deliberately leaves to a deployment
> **When** the test calls the module's example operation as an authenticated caller
> **Then** the operation answers, and the module's schema and its migrations have been applied by
> the migration pass
>
> — `spec.md §5, AC-02, verbatim` · full text: [spec.md](../spec.md)

### AC-04 — happy path, the example teaches the conventions

> **Given** a freshly generated module
> **When** the module author reads it
> **Then** they find one example that runs from the incoming request through validation, a handler
> returning a result rather than throwing, an entity with an application-generated identifier, and a
> stored row in the module's own schema
>
> — `spec.md §5, AC-04, verbatim` · full text: [spec.md](../spec.md)

### AC-12 — authorization, the generated example is closed by default

> **Given** a generated module's example operation, in a deployment that has supplied an
> authentication scheme
> **When** a caller without a valid identity invokes it
> **Then** the caller is denied, because the generated example is built on the shared base
> controller that requires an authenticated caller, and the generated module does not opt out
>
> — `spec.md §5, AC-12, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Write the example aggregate root with its domain event — the template's domain project
- [ ] Write the `DbContext` and the entity configuration, mapping to the module's own schema
- [ ] Write the command, its handler returning `ErrorOr<T>`, and its validator
- [ ] Write the controller action on the shared base controller, with no authorization opt-out
- [ ] Open every example file with a comment naming it a sample to delete

## Edge cases

| Case | Behaviour |
|---|---|
| Validation fails | The handler returns a validation result; the base controller renders it. The module maps no status code |
| The caller has no identity | Denied by the base controller; the module does nothing special |
| A module name that does not singularise | The entity name is the `--entity` option's job, in T8 |

## Definition of Done

- [ ] The generated example builds and its unit tests pass
- [ ] A test asserts the handler returns a result rather than throwing on invalid input
- [ ] Every example file carries its sample marker
- [ ] No status code is mapped inside the module
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
