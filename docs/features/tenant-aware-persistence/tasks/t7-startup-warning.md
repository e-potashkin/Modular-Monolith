---
id: T7
title: "Warn at startup when a caller may choose their own tenant"
layer: "ports"
deps: ["T6"]
blocks: []
acs: ["AC-04b"]
files_hint: ["src/Host/ModularMonolith.Host/Program.cs", "src/SharedKernel/ModularMonolith.SharedKernel.Api/Tenancy/"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "todo"
step: ""
---

# T7 — Warn at startup when a caller may choose their own tenant

## Place in the sequence

- **Blocked by:** T6 — tenant resolution middleware · **Blocks:** — · **Wave:** 3 — needs the setting the middleware reads.
- **Lane:** shares `Program.cs` with T6 and T10 — serialized.

## Why (user story)

> **As an** operator
> **I want** to see why a request was refused, without that reason reaching the caller
> **So that** I can tell a misconfigured client from someone probing for tenants
>
> — `spec.md §4, US-04, verbatim` · full text: [spec.md](../spec.md)

Delivers the operator-facing half of that story: the only signal that the request source is enabled.

## Inlined context

> At startup the service reads whether a tenant may be taken from the request. When it may, the
> service records a warning that callers whose credential names no tenant can choose their own —
> that warning is the only signal an operator gets that the setting is on.
>
> — `sad.md §6, flow F5 note, verbatim` · full text: [sad.md](../sad.md)

> A deployment may additionally enable a single configured place in the request as a source, used
> only when the credential names no tenant; that setting lets an otherwise-anonymous caller choose
> a tenant, and the service warns at startup when it is on.
>
> — `spec.md §6.1, AuthZ/AuthN impact, abridged` · full text: [spec.md](../spec.md)

> **Hard rule:** 'the gateway strips the header' is an assumption the service cannot verify. The
> setting's name must make the risk obvious.
>
> — `sad.md §11, R3 context, abridged` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — the warning is a startup record, not a response. Nothing about it reaches a caller.

## Acceptance criteria

### AC-04b — authorization

> **Given** a deployment that has enabled accepting the tenant from the request
> **When** the service starts
> **Then** it records a warning that callers without a tenant in their credential may choose their
> own tenant, so the condition is visible in the service's own startup record rather than only in
> whatever configured it
>
> — `spec.md §5, AC-04b, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Read the setting once at startup and record a warning when it is on — `src/Host/ModularMonolith.Host/Program.cs`
- [ ] Name the setting so the risk is legible without reading the documentation
- [ ] Record nothing when it is off — silence is the signal that the credential is the only source
- [ ] Include the configured field's name in the warning, so an operator can check the gateway strips it

## Edge cases

| Case | Behaviour |
|---|---|
| The setting is off | Nothing recorded |
| The setting is on | A warning at startup, naming the field and the consequence |
| The setting is on in production | Still only a warning — the service cannot tell environments apart, and refusing to start would be worse than being loud |

## Definition of Done

- [ ] A test asserts the warning is recorded when the setting is on
- [ ] A test asserts nothing is recorded when it is off
- [ ] The warning text names the field and says a caller may choose their own tenant
- [ ] lint + format clean
