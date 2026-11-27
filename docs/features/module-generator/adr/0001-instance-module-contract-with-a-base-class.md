---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-11-27"
feature_size: "M"
ticket: ""
---

# 0001 — Make the module contract an instance interface with a base class

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin

## Context

The skeleton's module contract is an interface of static abstract members: a module exposes `Name`,
`PresentationAssembly` and `Register` as statics, and the host reads them reflectively through a
descriptor. No module has ever been written against it, because `src/Modules/` is empty. The
generator is about to make writing modules cheap, so the contract is about to acquire users — and
once it has them, changing it means changing all of them.

## Decision drivers

- A generated module should state what differs from the default, not restate every member. A
  static interface can carry no implementation, so every module must supply every member.
- Deriving the schema and the migration order from the module name (ADR-0003) needs somewhere to
  live. A base class is that place; a static interface is not.
- The quality goal in §1 is that conventions are carried by generated code rather than remembered.
  Defaults in a base class carry them; required members do not.

## Considered options

1. **Keep the static-abstract interface** — no instances, no base class, every module restates
   every member.
2. **An instance interface with no base class** — a module becomes an object, but the defaults
   still have nowhere to live, so each module supplies them again.
3. **An instance interface with a base class supplying defaults** — a module is an object the host
   constructs; the base class carries the presentation assembly, the schema and the migration
   order.

## Decision outcome

**Chosen:** Option 3. It is the only option that can carry defaults, and defaults are what make a
generated module short enough to read.

The contract gains no pipeline hook in this pass. A module genuinely cannot contribute middleware
or map its own routes today, and the reference implementation this work was modelled on does
expose such a hook — but nothing upstream asks for one, no acceptance criterion exercises it, and
this document's own §5 says the generator should invent nothing a module author must later
unlearn. The gap is recorded in §11 instead. Adding a hook to a base class later is additive and
costs nothing now. When one is added, it should be two hooks rather than one: middleware and
endpoint mapping are ordered differently, and the reference's single hook — invoked during
endpoint mapping — registers a module's middleware after routing.

The cost accepted is that a module becomes constructible by anything. It is a registration object
with no state, so the risk is small; the gain in what a module does not have to write is not.

## Consequences

**Positive**
- A generated module states its name and its registrations, and nothing else.
- `ModuleBase` becomes the single place where a convention like the schema rule is expressed, and
  the obvious home for a pipeline hook when one is needed.
- Modules can be held in the container as a collection and addressed later by name.

**Negative**
- Every existing reference to the contract changes at once: the interface, the descriptor, the
  registry and the host. The step is not parallel-safe with other work.
- A module type must have a parameterless constructor, which the host relies on and nothing
  enforces at compile time.
- A module still cannot contribute middleware or map its own routes. Deferred, not solved.
- A module instance exists for the lifetime of the host, so a module author could be tempted to
  put state on it. The base class holds none, and the boundary suite is where such a rule would
  be enforced if it became a problem.
