---
id: T4
title: "Refuse to serve traffic without a module, and exempt the migration pass"
layer: "wiring"
deps: ["T3"]
blocks: ["T14"]
acs: ["AC-10"]
files_hint: ["src/Host/ModularMonolith.Host/Program.cs", "src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/", "src/Host/ModularMonolith.Host.Tests/"]
owner: "Eugene Potashkin"
estimate: "S"
context_budget: "S"
status: "todo"
step: ""
---

# T4 — Refuse to serve traffic without a module, and exempt the migration pass

## Place in the sequence

- **Blocked by:** T3 — Discover modules from the dependency manifest · **Blocks:** T14 — Correct the documents this change invalidates · **Wave:** 3 — needs discovery from T3.
- **Lane:** shares `src/Host/` with T3 — serialized.

## Why (user story)

> **As a** module author
> **I want** the service to refuse to start when it finds no module at all
> **So that** a mis-wired module fails at startup rather than answering nothing in production
>
> — `spec.md §4, US-06, verbatim` · full text: [spec.md](../spec.md)

Turns a silent zero into a loud startup failure, which is the failure mode discovery would otherwise introduce.

## Inlined context

> A host that finds no module refuses to serve traffic; it still runs a migration pass, so a service with no module yet can apply the platform's own migrations.
>
> — `sad.md §1 ¶ composition, verbatim` · full text: [sad.md](../sad.md)

> No configuration switch is added to disable the rule. An escape hatch in production code is a thing deployments eventually set; the skeleton's own smoke test instead registers a trivial module of its own.
>
> — `adr/0005 §Decision outcome, verbatim` · full text: [0005-refuse-to-serve-without-a-module.md](../adr/0005-refuse-to-serve-without-a-module.md)

> **Hard rule:** The rule's two paths, serving and migrating, must stay distinguishable in the host's startup, so a future change to how start modes are chosen has to keep this distinction.
>
> — `adr/0005 §Consequences, verbatim` · full text: [0005-refuse-to-serve-without-a-module.md](../adr/0005-refuse-to-serve-without-a-module.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

Internal — no API surface.

## Acceptance criteria

### AC-10 — authorization

> **Given** a service whose declared dependencies contain no module the service can recognise
> **When** the service is started to serve traffic
> **Then** it refuses to start and names what it searched and what it found, rather than starting
> healthy with no module registered; started instead to apply migrations, it runs the pass normally,
> so a service with no module yet can still migrate the platform's own tables
>
> — `spec.md §5, AC-10, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Throw at startup when discovery yields no module, naming what was searched and what was found — `src/SharedKernel/…Api/Modules/`
- [ ] Evaluate the refusal only on the serving path, after the `migrate` branch returns — `Program.cs`
- [ ] Give the skeleton smoke test a trivial module of its own so it boots — `src/Host/ModularMonolith.Host.Tests/`

## Edge cases

| Case | Behaviour |
|---|---|
| `-- migrate` on a host with no module | The pass runs and applies the platform tables; no refusal |
| Serving with no module | Refuses, naming what was searched and what was found |
| A deployment wanting a module-less service | Not supported; there is no switch, by decision |

## Definition of Done

- [ ] A test asserts serving refuses with no module and the message names what was searched
- [ ] A test asserts the migrate path runs with no module
- [ ] The smoke test boots with its own module
- [ ] lint + vet clean
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
