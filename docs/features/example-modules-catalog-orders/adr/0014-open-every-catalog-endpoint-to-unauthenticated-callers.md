---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
ticket: "none — roadmap step 10"
---

# 0014 — Open every Catalog endpoint to unauthenticated callers as the third recorded opt-out

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Eugene Potashkin (owner). Decided in `spec.md` on 2026-12-22 and recorded here; the `design` walk did not re-open it.

## Context

The shared `ApiController` carries `[Authorize]`, so every endpoint is closed unless it opts out. Two opt-outs are recorded today: the Orders example and the generator's sample. The Catalog is a second example module, and discontinuing a product cancels every open order that carries it. `.claude/rules/security.md` says an opt-out is a deliberate decision with a human behind it.

## Decision drivers

- AC-14: both example modules serve a caller that presents no credentials, and anything that does not opt out still refuses.
- `spec.md` §6.1: a security review is required, and the rule files that say 'those two are the whole of it' are corrected in the same change.
- The skeleton chooses no authentication scheme, so a closed example endpoint cannot be called at all.

## Considered options

1. **Opt out on the Catalog controller** — the Catalog's controller carries `[AllowAnonymous]`, recorded in `security.md` and `AGENTS.md` as the third opt-out.
2. **Keep the Catalog closed** — leave the default, and let the Catalog's tests register a test-only authentication scheme. Rejected by the owner in `spec.md` on 2026-12-22; listed because it is the alternative a reader will ask about.

## Decision outcome

**Chosen:** Opt out on the Catalog controller. An example nobody can call teaches nothing, which is the reason already recorded for Orders, and Orders cannot be exercised end to end without products.

## Consequences

**Positive**
- Both examples can be called the same way, by tests and by a person reading them.
- The decision is written where a module author reads it.

**Negative**
- Anyone who reaches the service can discontinue a product and so cancel open orders.
- The list of recorded opt-outs grows from two to three.

**Neutral**
- The closed default is untouched and keeps its test.
- The example must not be deployed where it can be reached; a real service closes it when it chooses a scheme.

## Links

- Spec: [[../spec.md]]
- SAD: [[../sad.md]] §8
- Related ADR: none
