---
status: Superseded
owner: "Eugene Potashkin"
reviewers: []
updated_at: "2026-12-22"
feature_size: "XL"
ticket: ""
---

# 0005 — Pin MediatR and MassTransit below their commercial lines

- **Status:** Superseded on 2026-12-22 by the owner's decision recorded here
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin
- **What replaced it:** The skeleton no longer references MassTransit or RabbitMQ. MediatR is no longer
  pinned and moved from 12.5.0 to 15.0.0. From 13.0.0 its licence is the Reciprocal Public License
  1.5 or a commercial licence. A project generated from this skeleton inherits that obligation, which
  is the cost this record had avoided. The text below is the original record.

## Context

Several libraries that are standard in .NET backends changed licence during 2025 and 2026. A
skeleton is copied into other projects, so any licence obligation it carries is inherited by
people who never chose it. Verified against the publishers' own pages on 2026-11-27:

| Library | Commercial from | Free line |
|---|---|---|
| MediatR | 13.0.0 | 12.5.0 and earlier, Apache-2.0 |
| MassTransit | 9.0 | 8.x, support ends 2026-12-31 |
| FluentAssertions | 8.0 | 7.x, Apache-2.0 indefinitely |
| AutoMapper | 15.0.0 | 14.x and earlier, MIT |

MediatR and AutoMapper offer a free community licence below five million dollars of revenue,
re-confirmed yearly; MassTransit offers a full discount below one million.

## Decision drivers

- Nothing the skeleton depends on should impose a licence obligation on a project generated from it.
- The team already knows MediatR and MassTransit.
- A revenue-threshold licence converts into a forced migration exactly when a project becomes
  successful, which is the worst moment for it.

## Considered options

1. **Pin each library at its last free version** — MediatR 12.5.0, MassTransit 8.x.
2. **Adopt the free replacements** — Mediator (MIT, source-generated) and Wolverine (MIT).
3. **Use current versions under the community or discount licences.**
4. **Drop the abstractions** — no mediator, raw RabbitMQ client.

## Decision outcome

**Chosen: Option 1, pin at the last free versions.** The owner chose familiarity and zero migration
cost over currency. Option 3 was rejected because the obligation would pass to every consuming
project along with its annual re-confirmation. Option 2 remains the documented exit: Wolverine
covers both the mediator and the message-bus roles, so adopting it would also collapse two
dependencies into one.

For test assertions the same problem was resolved differently. TUnit was chosen as the test
framework, and it ships its own MIT-licensed assertion library, so no pinned assertion dependency
is needed at all.

## Consequences

**Positive**
- No licence obligation travels with the skeleton.
- The APIs the team already knows, with no migration work.

**Negative**
- **MassTransit 8.x loses support on 2026-12-31**, about one month after this decision. The
  skeleton therefore adopts an unsupported message-bus version from the start.
- MediatR 12.5.0 last shipped in April 2025 and will receive no fixes, including for .NET 11
  compatibility problems should any appear.
- A contributor who upgrades either package without reading this record silently acquires a
  commercial obligation.

**Neutral**
- Both libraries are used only through SharedKernel abstractions, so replacing either is contained
  to the SharedKernel rather than spread across module code.
- Central package management means the pinned versions are declared in one file, where a version
  range can enforce the ceiling.

## Links

- Idea brief: [[../idea-brief.md]]
- Architecture map: [[../architecture-map.md]]
