---
status: current
updated_at: "2026-12-22"
scope: feature
---

# CONTEXT — example-modules-catalog-orders

Feature-scoped glossary. Terms defined here win over the repository-wide glossary and over
`orders-write-side/CONTEXT.md` for this feature only.

## Glossary

### Roles

- **Calling service** — the caller that manages products and places, confirms, cancels and reads
  orders over the service's HTTP surface. In this repository it is whatever the tests drive. The
  modules learn nothing about it: the example requires no authentication and reads no identity.
- **Module author** — a developer adding a module to a service built from this skeleton. They
  read the two example modules to learn the conventions before writing their own.
- **Skeleton maintainer** — a developer changing the shared kernel, the host, the module
  generator or the rule files of this repository.
- **Operator** — whoever deploys the service and runs the migration pass before traffic is
  served.

### Terms

- **Catalog** — the upstream example module. It owns products and knows nothing about orders.
  NOT *Inventory*: the Catalog holds no stock and reserves nothing.
- **Orders** — the downstream example module. It owns orders and depends on the Catalog through
  the Catalog's contracts only.
- **Product** — the aggregate root the Catalog owns: a name, a price and a product status.
- **Product status** — **active** on creation, then **discontinued**. Discontinued is final.
- **Order** — the aggregate root the Orders module owns. It carries at least one order line and
  moves through the order lifecycle. It belongs to nobody.
- **Order line** — a child of the order: one product identifier, a quantity and a price
  snapshot. Lines change only through the order.
- **Price snapshot** — the product's price copied onto an order line when the order is placed.
  The order owns the copy and never reads the price from the Catalog again. This feature offers
  no price change. NOT the product's *current price*.
- **Order lifecycle** — **placed** on creation, then **confirmed** or **cancelled**. Both are
  final.
- **Open order** — an order still in the placed state.
- **Factory** — the one static method that builds an aggregate and raises its created event. It
  returns the aggregate directly and checks nothing; the request's shape is checked before it.
- **Transition method** — a named method on an aggregate that either makes a move and raises a
  domain event, or refuses it and returns the reason. The handler returns that reason unchanged.
  Replaces the *guard predicate plus silent method* pair of `orders-write-side`.
- **Domain event** — a fact raised by an aggregate and handled inside the module that raised it.
- **Service contract** — an interface a module publishes in its contracts for other modules to
  call in process, synchronously. The owning module implements it.
- **Module event** — a small fact a module publishes in its contracts for other modules to react
  to, in process and after the publishing module's change is stored. NOT an *integration event*:
  that term is reserved here for service-to-service messaging through a broker, which this
  feature does not build.
- **Event bus** — the shared-kernel piece that carries a module event from the module that
  publishes it to the modules that handle it, inside one process. It stores nothing, so an event
  not yet delivered when the process stops is lost.
- **Flat handler** — a command or query handler that implements its contract directly and reads
  top to bottom, with no handler base class. Two similar handlers repeat their steps.
- **Follow-up machinery** — everything `orders-write-side` built so a command could report a
  domain-event handler that failed after the commit: the follow-up report on the save, the
  dispatch result, the follow-up mark on the order and the re-raise. This feature deletes it.
