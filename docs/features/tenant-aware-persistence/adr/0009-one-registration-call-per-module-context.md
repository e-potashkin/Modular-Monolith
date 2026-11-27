---
status: Accepted
owner: "Eugene Potashkin"
reviewers: []
updated_at: "2026-11-27"
feature_size: "L"
ticket: ""
---

# 0009 — Give a module tenant-aware data access through one registration call

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin

## Context

Each module owns a database context, a schema inside every tenant database, and its own migrations.
Something must connect that context to the current tenant's database, point it at the module's
schema, and keep its migrations history where [ADR-0004](../../../adr/0004-module-owned-migrations.md)
requires. Whatever shape that takes is copied by every module written afterwards, so it is settled
once and then inherited.

## Decision drivers

- A module author writes zero tenancy code; the goal is that there is nothing to get right.
- The wiring must be all-or-nothing. A partially applied tenancy configuration is the failure this
  increment exists to prevent.
- The skeleton already registers a module's migration target with one explicit call; a second,
  symmetrical call is one idiom rather than two.

## Considered options

1. **One registration call per module context**, naming the module's schema; the shared kernel
   wires connection, schema and migrations history behind it.
2. **A base class** the module's context inherits, which carries the behaviour.
3. **Convention-based discovery** — any context found in a module assembly is wired automatically.

## Decision outcome

**Chosen: Option 1.** One call, applied whole, matching the existing migration-target registration
so a module declares its persistence in two symmetrical lines.

Option 2 was rejected on two grounds: it spends the single base class a context can have, and it
couples every module's context to a shared-kernel type at compile time, which the architecture
tests would then have to carve an exception for. Option 3 was rejected because the host registers
modules explicitly on purpose — nothing self-registers — and contradicting that principle in the
one place where being wrong is most expensive is the wrong trade. It would also need an
undiscoverable opt-out for any context that should not be tenant-scoped.

## Consequences

**Positive**
- A module's persistence is two lines, neither of which mentions tenants.
- The tenancy wiring cannot be half-applied.
- Adding a module does not require understanding how tenancy works.

**Negative**
- The call hides a great deal, so a reader must go to the shared kernel to see what it does.
- The shared kernel's version of that call is load-bearing for every module; changing its signature
  is a change to every module.

**Neutral**
- A context that should NOT be tenant-scoped simply does not use the call, which is visible by its
  absence rather than by an opt-out.

## Links

- Specification: [[../spec.md]] §5 AC-06
- Architecture document: [[../sad.md]] §4, §5
- Related ADR: [[0008-establish-the-tenant-in-middleware]], [[../../../adr/0004-module-owned-migrations]]
