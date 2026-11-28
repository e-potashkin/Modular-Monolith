---
status: current
updated_at: "2026-11-28"
scope: feature
---

# CONTEXT — orders-write-side

Feature-scoped glossary. Terms defined here win over the repository-wide glossary for this
feature only.

## Glossary

### Roles

- **Calling service** — the authenticated caller that places, confirms, cancels and reads orders
  over the service's HTTP surface. In a real deployment it is another service or a front end; in
  this repository it is whatever the integration tests drive. It is the actor every acceptance
  criterion in §5 speaks about unless another role is named.
- **Module author** — a developer adding a module to a service built from this skeleton. They
  read the Orders module to learn the conventions before writing their own. They are the reason
  an example module exists at all.
- **Skeleton maintainer** — a developer changing the SharedKernel, the host or the build
  configuration of this repository. The domain-event dispatcher lands in their area.
- **Operator** — whoever deploys the service and runs the migration pass before traffic is
  served.

### Terms

- **Order** — the aggregate root this module owns. It belongs to one customer, carries at least
  one order line, and moves through the order lifecycle. It is created through a static factory,
  never by assigning properties.
- **Order line** — a child of the order: one product identifier and a quantity. Order lines are
  exposed as a read-only collection and are only ever changed through the order.
- **Customer** — the party an order belongs to, held as an identifier only and taken from the
  caller identity, never from the request. **No customer module exists in this repository.**
  Nothing here validates that the identifier names a real customer, and no foreign key points at
  one; see *cross-context identifier*.
- **Cross-context identifier** — a value owned by a bounded context that is not this module —
  the customer and the product on an order line. The Orders module stores it, scopes its own
  rules by it, and never resolves it. Validating it would mean reading another module's tables,
  which rule 4 forbids.
- **Order lifecycle** — the states an order moves through: **placed** on creation, then
  **confirmed** or **cancelled**. Each move is a named method on the order that raises a domain
  event. There is no path back out of confirmed or cancelled.
- **Guard predicate** — a method on the order that answers whether a move is allowed —
  `CanCancel()`, `IsOwner(callerId)`. The rule lives on the aggregate; the handler asks the
  predicate and returns the matching error. A guard never throws.
- **Caller reference** — the calling service's own reference for an order, supplied with the
  request. The pair of customer and caller reference is unique, which is what makes placing an
  order safe to retry.
- **Retry-safe** — a repeated request with the same customer and caller reference, carrying the
  same contents, yields the same order and reports success. The calling service cannot tell a
  retry from the original, with one named exception: when the first attempt stored the order and
  then failed partway through its follow-up work, the retry finishes that work rather than
  reporting success immediately. A repeat carrying *different* contents is refused, not
  swallowed. This repository's rules call the general property *idempotent*; *retry-safe* is used
  here because it names what the calling service observes.
- **Ownership** — the rule that a calling service may act on an order only when the order belongs
  to the customer the caller's identity names. It is enforced by a guard predicate on the order.
- **Caller identity** — the customer a request is acting for, read from a claim on the
  authenticated caller. **The skeleton chooses no authentication scheme**, so the claim is
  supplied by whatever scheme a deployment adds, and by a stand-in scheme in tests.
- **Domain-event dispatcher** — the SharedKernel piece that collects the events raised on tracked
  aggregates and hands them to their handlers after the unit of work commits. It does not exist
  today; this feature builds it.
- **Integration event** — a fact published across a module boundary, after the transaction
  commits. **Out of scope here** — the outbox, the broker and the idempotent consumer are
  roadmap step 5.
- **Sample slice** — the one example passing through every layer that the module generator
  produced. Every file carries `// SAMPLE: delete this file`. This feature deletes it.
- **Follow-up work** — the work the handlers of an order's domain events owe once the order is
  stored: it runs after the unit of work commits, and the order records it as unfinished when any
  of those handlers fails. NOT an *integration event* — that crosses a module boundary, is
  published through the outbox after the transaction and belongs to roadmap step 5, while
  follow-up work runs in process and inside this module.
