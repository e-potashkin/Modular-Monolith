---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
ticket: "none — roadmap step 10"
---

# 0008 — Return the refusal reason from the transition method and build aggregates with a factory that checks nothing

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Eugene Potashkin (owner). Decided in `spec.md` on 2026-12-22 and recorded here; the `design` walk did not re-open it.

## Context

Today an aggregate exposes a guard predicate (`IsValidTransition`) that the handler asks, and a separate method that makes the move silently. The factory returns `ErrorOr<Order>` and re-checks what the validator already checked. `spec.md` §1 adopts the production shape: a factory that returns the aggregate and checks nothing, and transition methods that either make the move and raise a domain event, or refuse and return the reason.

## Decision drivers

- AC-15: the aggregate is built through one factory and changed only through transition methods.
- AC-04b and AC-10: a refused move changes nothing and names the reason.
- Quality goal 1 (exemplarity): the handler returns the reason unchanged.

## Considered options

1. **Transition method returns the reason** — `Discontinue`, `Confirm` and `Cancel` return `ErrorOr<Success>`; the factory returns the aggregate directly.
2. **Guard predicate plus silent method** — keep `IsValidTransition` and a void method; the handler asks first and picks the error. Rejected by the owner in `spec.md` on 2026-12-22; listed because it is the alternative a reader will ask about.

## Decision outcome

**Chosen:** Transition method returns the reason. The rule and its reason sit in one method, and the handler cannot call the move without the check. Shape and range stay in the FluentValidation validator, which runs before the handler, so the factory has nothing left to check.

## Consequences

**Positive**
- A move cannot be made around its rule.
- A handler has one call and one early return for each transition.

**Negative**
- The domain layer returns `ErrorOr` values from behaviour methods, so the error catalog is read by the aggregate itself.
- A caller that builds an aggregate without the validator, such as a test or a later module, gets no check from the factory.

**Neutral**
- `.claude/rules/system-design.md` and the conventions table in `AGENTS.md` are rewritten: the guard-predicate row becomes the transition-method row.
- Business rules still never throw.

## Links

- Spec: [[../spec.md]]
- SAD: [[../sad.md]] §4
- Related ADR: [[0005-delete-the-follow-up-machinery]]
