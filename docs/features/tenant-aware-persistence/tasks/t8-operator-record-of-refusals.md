---
id: T8
title: "Record why a request was refused without telling the caller"
layer: "ports"
deps: ["T6"]
blocks: []
acs: ["AC-11"]
files_hint: ["src/SharedKernel/ModularMonolith.SharedKernel.Api/Tenancy/"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "todo"
step: ""
---

# T8 — Record why a request was refused without telling the caller

## Place in the sequence

- **Blocked by:** T6 — tenant resolution middleware · **Blocks:** — · **Wave:** 3 — needs the middleware that produces the three refusal cases.
- **Lane:** shares `…Api/Tenancy/` with T6 — serialized.

## Why (user story)

> **As an** operator
> **I want** to see why a request was refused, without that reason reaching the caller
> **So that** I can tell a misconfigured client from someone probing for tenants
>
> — `spec.md §4, US-04, verbatim` · full text: [spec.md](../spec.md)

Delivers the asymmetry that story asks for: full detail inward, nothing outward.

## Inlined context

> A refusal records the reason and the attempted identifier. Connection pressure is observed on
> the database server rather than inferred from the service.
>
> — `sad.md §8, Observability, verbatim` · full text: [sad.md](../sad.md)

> **Hard rule:** a tenant's location is a credential. It is never logged, never returned, and never
> used as a cache key in anything a human reads.
>
> — `sad.md §8, Secrets, verbatim` · full text: [sad.md](../sad.md)

> A burst of rejected requests across many distinct tenant identifiers from one source is only
> visible if rejections are recorded **with** the attempted identifier.
>
> — `sad.md §11, R3 rationale, abridged` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes. Refusals are recorded as service output, not persisted.

## API contract

The refusal response carries `{code, message}` and **no `details`** — anything in `details` would
distinguish the three cases and undo AC-02. Nothing this task records reaches the response.

— `contracts/openapi.yaml, components.schemas.Error.details, verbatim` · full text: [openapi.yaml](../contracts/openapi.yaml)

## Acceptance criteria

### AC-11 — happy path

> **Given** a request refused because its tenant could not be established
> **When** the operator reads the service's own record of that refusal
> **Then** it names which of the three reasons applied and which tenant identifier was attempted,
> while the caller's answer still revealed none of it
>
> — `spec.md §5, AC-11, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Record each refusal with its reason — missing, unknown, or disabled — and the attempted identifier — `…Api/Tenancy/`
- [ ] Never record the tenant's location or any part of a connection string
- [ ] Keep the recorded reason out of the response body, headers and status
- [ ] Make the three reasons distinguishable to an operator and indistinguishable to a caller

## Edge cases

| Case | Behaviour |
|---|---|
| No tenant supplied | Recorded as such; the identifier field is empty, not invented |
| Unknown identifier | Recorded with the identifier attempted |
| Disabled tenant | Recorded with the identifier, distinctly from unknown |
| Many refusals from one source | Each recorded, so a probing burst is visible |
| A refusal for a tenant whose location was read | The location never appears in the record |

## Definition of Done

- [ ] A test asserts all three reasons are recorded distinctly
- [ ] A test asserts the responses for all three remain byte-identical
- [ ] A test asserts no record contains a connection string or a location
- [ ] lint + format clean
