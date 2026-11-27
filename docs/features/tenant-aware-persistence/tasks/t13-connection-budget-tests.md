---
id: T13
title: "Prove the connection figures are the service’s, not the registry’s"
layer: "tests"
deps: ["T10"]
blocks: []
acs: ["AC-12"]
files_hint: ["tests/"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---

# T13 — Prove the connection figures are the service’s, not the registry’s

## Place in the sequence

- **Blocked by:** T10 — host composition · **Blocks:** — · **Wave:** 5 — needs the connection holder composed.
- **Lane:** own lane.

## Why (user story)

> **As an** operator
> **I want** the service's resource use to stay bounded as tenants are added
> **So that** growth does not end in an outage that only a restart clears
>
> — `spec.md §4, US-06, verbatim` · full text: [spec.md](../spec.md)

Delivers the measurable half of that story: the bound is asserted against a real server rather than claimed.

## Inlined context

> A test registering a tenant whose location asks for 50 connections, then asserting the database
> shows at most 4 for it under concurrent load.
>
> — `spec.md §6, Connections held per tenant, measurement, verbatim` · full text: [spec.md](../spec.md)

> Connections held for an idle tenant — 0 within 70 s of its last use, **without the tenant being
> evicted or its entry removed**.
>
> — `spec.md §6, Connections held for an idle tenant, verbatim` · full text: [spec.md](../spec.md)

> **Hard rule:** release is triggered by the registry only — never by the tenant being idle, and
> never by a count being exceeded.
>
> — `sad.md §6, flow F4 note, verbatim` · full text: [sad.md](../sad.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes. Registers tenants whose stored location deliberately asks for more connections than the service allows.

## API contract

Internal — these assertions are made against the database server, not through the API.

## Acceptance criteria

### AC-12 — error

> **Given** a service serving many tenants over a long period
> **When** a tenant's held entry expires and the service re-reads the registry, finding the tenant no
> longer enabled or placed at a different location
> **Then** the connections that copy of the service was holding for that tenant are released once
> work already in flight for it has finished, and that copy then holds none for it. Expiry triggers
> the re-read whether or not anything is asking for that tenant, so a tenant that has gone quiet is
> still noticed; the deadline is therefore the staleness window plus one registry read. Releasing is
> never triggered by a tenant merely being idle or by a count being exceeded: an idle tenant's
> connections are already returned without releasing anything, and releasing underneath work in
> flight is how a service breaks requests it had already accepted. Each copy detects and releases on
> its own schedule, so the criterion is about one copy, not the fleet
>
> — `spec.md §5, AC-12, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Register a tenant whose location asks for 50 connections; drive concurrent load; assert the server shows at most 4 — `tests/`
- [ ] Drive 8 concurrent operations for one tenant; assert waiting and a timeout, not a fifth connection
- [ ] Stop traffic; assert 0 connections within 70 seconds and that the tenant is still held
- [ ] Name 1000 unknown identifiers; assert 0 retained and 0 connections opened
- [ ] Disable a tenant mid-request; assert the in-flight request completes before release

## Edge cases

| Case | Behaviour |
|---|---|
| The registered location asks for more than the service allows | The service's figure wins |
| A tenant idles | Connections return without the tenant being evicted — eviction would be the bug |
| Release races an in-flight request | The request completes; release waits |
| The server's limit is lower than the configured product | Startup fails, which this test also asserts |

## Definition of Done

- [ ] Each of the five assertions above has its own test and passes
- [ ] The idle test distinguishes connections returning from the tenant being evicted
- [ ] The tests read the connection count from the server, not from the service
- [ ] lint + format clean
