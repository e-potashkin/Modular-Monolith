# Changelog — example-modules-catalog-orders

## example-modules-catalog-orders — Two simple example modules, and the boundary between them

**Date:** 2026-12-22. **Roadmap step:** 10.

**What:** The repository now has two example modules. The Catalog owns products and their prices.
Orders places orders for those products. A module author can copy both ways one module reaches another:

- **A service contract call.** Orders asks the Catalog once, about all the products of an order.
- **A module event.** The Catalog publishes that a product is discontinued. Orders then cancels its
  open orders that carry the product.

The follow-up machinery, the caller reference and the concurrency token are gone. The shared kernel,
the generator's sample and the rule files now show the same simple shape as the two modules.

**Why:** The earlier Orders example was harder to read than the production code it followed. Its
placement handler had 197 lines, and most of them were recovery code. It now has 44. No example
crossed a module boundary before this change. See [spec](./spec.md) §1 and §2. The main decisions are:

- [ADR-0001](./adr/0001-return-a-verdict-per-product-from-one-batch-service-contract-call.md) — one
  call returns a verdict for each product.
- [ADR-0002](./adr/0002-deliver-module-events-through-an-in-memory-channel-and-a-hosted-reader.md) —
  module events travel in memory.
- [ADR-0004](./adr/0004-fail-the-request-from-a-host-exception-handler-when-a-domain-event-handler-fails.md) —
  a domain-event handler that fails makes the request fail.
- [ADR-0005](./adr/0005-delete-the-follow-up-machinery.md) — the follow-up machinery is deleted.
- [ADR-0013](./adr/0013-forbid-cycles-among-module-contract-dependencies.md) — contract dependencies
  between modules form no cycle.

**Also in this change:** The owner made these decisions after the review, on 2026-12-22.

- **Service-to-service messaging left the skeleton.** The outbox table, RabbitMQ and the MassTransit
  pins are removed, because nothing used them. The [roadmap](../../roadmap.md) drops steps 5 and 8.
- **The `core` schema is removed.** It held no other table. The migration pass now runs the modules
  only, so the part of AC-19 about the platform's tables no longer applies.
- **The NuGet packages are on their latest stable versions.** MediatR stays pinned at 12.5.0, its last
  free version ([ADR-0005](../../adr/0005-pin-free-library-versions.md)).

**How to use:** The full contract is [openapi.yaml](./contracts/openapi.yaml).

1. Add a product: `POST /api/v1/products` with `{"name": "Widget", "price": 19.99}`.
2. Place an order: `POST /api/v1/orders` with `{"lines": [{"productId": "<id>", "quantity": 3}]}`.
3. Discontinue the product: `POST /api/v1/products/<id>/discontinue`.
4. Read the order: `GET /api/v1/orders/<id>`. Its status becomes `cancelled` shortly after step 3.

To write your own module, start from the [Catalog](../../../src/Modules/Catalog/README.md) and
[Orders](../../../src/Modules/Orders/README.md) READMEs.

**Breaking changes to the wire contract:**

- Placing an order takes no caller reference. The same request sent twice creates two orders
  ([ADR-0006](./adr/0006-accept-duplicate-placement-without-a-caller-reference.md)).
- Every order line names a product the Catalog holds, and the answer shows the line's price.
- A product that cannot be ordered makes the request answer 409, with a reason for each product.

**Operational notes:**

- **Migration:** The Catalog gets a first migration, `InitialCreate`. The two old Orders migrations are
  replaced by one new `InitialCreate`
  ([ADR-0012](./adr/0012-replace-the-orders-migrations-with-one-initial-migration-per-module.md)).
  Run the migration pass with `-- migrate`.
- **An existing database must be recreated.** The new Orders migration does not upgrade a database that
  holds the old Orders tables. No deployed database exists, so this concerns local databases only.
  For the local stack, `docker compose -f docker-compose.infrastructure.yml down -v` deletes the
  data of every local dependency, not only PostgreSQL.
- **Migration failures:** the first target is now the first module, the Catalog. If it fails, the pass
  stops and Orders does not migrate ([ADR-0006](../../adr/0006-migration-failure-policy.md)).
- **Feature flag / config:** none. The service no longer reads the `RabbitMq` connection string, and
  readiness no longer checks RabbitMQ. If the local stack still runs its container, add
  `--remove-orphans` to the next `up` command.
- **Security:** every endpoint of both modules is open to any caller, by decision
  ([ADR-0014](./adr/0014-open-every-catalog-endpoint-to-unauthenticated-callers.md)). Do not deploy the
  examples where an untrusted caller can reach them. The closed default for other endpoints is unchanged.
- **Rollback:** revert the merge, then recreate the local database.

**Accepted limits:** Do not copy these into a service where they cost money. Spec §1 records them.

- A request can report failure although its change is stored.
- Two moves that race on one order can both be stored.
- A module event still waiting when the process stops is lost, and a reaction that fails is not retried.
- An order placed or confirmed while its product is being discontinued can miss the cancellation.

**Acceptance criteria delivered:** all 24 criteria of [spec](./spec.md) §5, AC-01 to AC-19.
