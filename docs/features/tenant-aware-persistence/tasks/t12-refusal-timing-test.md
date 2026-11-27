---
id: T12
title: "Prove unknown and disabled tenants cannot be told apart by timing"
layer: "tests"
deps: ["T10"]
blocks: []
acs: ["AC-02b"]
files_hint: ["tests/"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "todo"
step: ""
---

# T12 — Prove unknown and disabled tenants cannot be told apart by timing

## Place in the sequence

- **Blocked by:** T10 — host composition · **Blocks:** — · **Wave:** 5 — needs the middleware composed.
- **Lane:** own lane.

## Why (user story)

> **As an** operator
> **I want** to see why a request was refused, without that reason reaching the caller
> **So that** I can tell a misconfigured client from someone probing for tenants
>
> — `spec.md §4, US-04, verbatim` · full text: [spec.md](../spec.md)

Delivers the measurable half of that story: the refusal reveals nothing, including through its duration.

## Inlined context

> Unknown and disabled take the same route through the registry, so their refusals cannot be told
> apart by timing.
>
> — `sad.md §6, flow F2 note, verbatim` · full text: [sad.md](../sad.md)

> A request naming no tenant at all is refused before the registry is consulted and may be
> measurably faster: that reveals only that the caller supplied nothing, which the caller already
> knows.
>
> — `spec.md §5, AC-02b, abridged` · full text: [spec.md](../spec.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes. Needs one disabled tenant registered.

## API contract

Exercises the shared refusal response. Asserts the bodies are byte-identical as well as the timings close.

## Acceptance criteria

### AC-02b — error, timing

> **Given** one thousand refused requests naming unknown tenants and one thousand naming disabled
> tenants, measured under the same conditions
> **When** an observer compares the two median refusal times
> **Then** they differ by no more than one millisecond, which is below the noise of a network round
> trip and so carries no usable signal about which tenant identifiers exist. A request naming no
> tenant at all is refused before the registry is consulted and may be measurably faster: that
> reveals only that the caller supplied nothing, which the caller already knows, and equalising it
> would mean paying a lookup on every anonymous request
>
> — `spec.md §5, AC-02b, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Register one enabled and one disabled tenant — `tests/`
- [ ] Issue 1000 requests naming unknown tenants and 1000 naming the disabled one, under the same conditions
- [ ] Compare the two medians, asserting they differ by no more than one millisecond
- [ ] Assert the response bodies, status and headers are identical across both populations
- [ ] Keep the no-tenant case out of this comparison, and say in the test why

## Edge cases

| Case | Behaviour |
|---|---|
| A cold cache skews the first requests | Warm up before measuring, and say so in the test |
| The machine is noisy | Compare medians, not means, and state the tolerance |
| The no-tenant case is included by mistake | The test would fail — it is refused earlier and is meant to be faster |

## Definition of Done

- [ ] The test asserts medians within one millisecond over 1000 samples each
- [ ] The test asserts identical bodies, status and headers
- [ ] The test documents why the no-tenant case is excluded
- [ ] lint + format clean
