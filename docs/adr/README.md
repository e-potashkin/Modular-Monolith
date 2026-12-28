# Architecture decision records

Each folder numbers its records from 0001, so name the folder when you cite a record from outside it.
Tenancy later left the skeleton ([ADR-0011](./0011-tenancy-is-not-part-of-the-skeleton.md)); the tenancy records stay as the history of that design.

## Skeleton

Decisions about the skeleton as a whole. Files are in this folder.

| ADR | Title | Status |
|---|---|---|
| [0001](./0001-target-net-11.md) | Target .NET 11 | Accepted |
| [0002](./0002-modular-monolith-with-per-module-layers.md) | Organize the system as a modular monolith with per-module layers | Accepted |
| [0003](./0003-database-per-tenant.md) | Give each tenant its own database | Superseded by [ADR-0011](./0011-tenancy-is-not-part-of-the-skeleton.md) on 2026-11-27 |
| [0004](./0004-module-owned-migrations.md) | Give each module its own schema and its own migrations | Accepted |
| [0005](./0005-pin-free-library-versions.md) | Pin MediatR and MassTransit below their commercial lines | Accepted |
| [0006](./0006-migration-failure-policy.md) | Stop on the first target, continue after one has succeeded | Accepted |
| [0007](./0007-per-tenant-data-source-not-context-pooling.md) | Hold one connection pool per tenant and create data access objects per unit of work | Superseded by [ADR-0011](./0011-tenancy-is-not-part-of-the-skeleton.md) on 2026-11-27 |
| [0008](./0008-establish-the-tenant-in-middleware.md) | Establish the tenant in request handling, before routing | Accepted |
| [0009](./0009-one-registration-call-per-module-context.md) | Give a module tenant-aware data access through one registration call | Accepted |
| [0010](./0010-per-tenant-runner-for-background-work.md) | Enter a tenant scope through a runner for work across tenants, and a pipeline hook for work within one | Accepted |
| [0011](./0011-tenancy-is-not-part-of-the-skeleton.md) | Tenancy is not part of the skeleton | Accepted |

## Catalog and Orders

Decisions about the two example modules and how they talk. Files are in `catalog-orders/`.

| ADR | Title | Status |
|---|---|---|
| [0001](./catalog-orders/0001-return-a-verdict-per-product-from-one-batch-service-contract-call.md) | Return a verdict per product from one batch service contract call | Accepted |
| [0002](./catalog-orders/0002-deliver-module-events-through-an-in-memory-channel-and-a-hosted-reader.md) | Deliver module events through an in-memory channel and a hosted reader | Accepted |
| [0003](./catalog-orders/0003-reuse-the-kernel-event-bus-for-module-events.md) | Reuse the kernel event bus for module events and delete the integration-event contract | Accepted |
| [0004](./catalog-orders/0004-fail-the-request-from-a-host-exception-handler-when-a-domain-event-handler-fails.md) | Fail the request from a host exception handler when a domain-event handler fails | Accepted |
| [0005](./catalog-orders/0005-delete-the-follow-up-machinery.md) | Delete the follow-up machinery from the kernel, the modules and the generator | Accepted |
| [0006](./catalog-orders/0006-accept-duplicate-placement-without-a-caller-reference.md) | Accept duplicate placement instead of keying placement on a caller reference | Accepted |
| [0007](./catalog-orders/0007-accept-racing-moves-without-a-concurrency-token.md) | Accept racing moves on one order instead of carrying a concurrency token | Accepted |
| [0008](./catalog-orders/0008-return-the-refusal-reason-from-the-transition-method.md) | Return the refusal reason from the transition method and build aggregates with a factory that checks nothing | Accepted |
| [0009](./catalog-orders/0009-publish-the-module-event-from-a-catalog-domain-event-handler.md) | Publish the module event from a Catalog domain-event handler | Accepted |
| [0010](./catalog-orders/0010-cancel-every-open-order-for-a-discontinued-product-in-one-save.md) | Cancel every open order for a discontinued product in one save | Accepted |
| [0011](./catalog-orders/0011-copy-the-price-onto-the-order-line-at-placement.md) | Copy the price onto the order line at placement | Accepted |
| [0012](./catalog-orders/0012-replace-the-orders-migrations-with-one-initial-migration-per-module.md) | Replace the Orders migrations with one initial migration per module | Accepted |
| [0013](./catalog-orders/0013-forbid-cycles-among-module-contract-dependencies.md) | Forbid cycles among module contract dependencies with a full graph check | Accepted |
| [0014](./catalog-orders/0014-open-every-catalog-endpoint-to-unauthenticated-callers.md) | Open every Catalog endpoint to unauthenticated callers as the third recorded opt-out | Accepted |
| [0015](./catalog-orders/0015-page-the-product-list-by-page-number-with-a-total.md) | Page the product list by page number with a total | Accepted |

## Module generator

Decisions about `new-module` and the module contract. Files are in `module-generator/`.

| ADR | Title | Status |
|---|---|---|
| [0001](./module-generator/0001-instance-module-contract-with-a-base-class.md) | Make the module contract an instance interface with a base class | Accepted |
| [0002](./module-generator/0002-discover-modules-from-the-dependency-manifest.md) | Discover modules from the dependency manifest instead of an explicit list | Accepted |
| [0003](./module-generator/0003-derive-the-schema-and-migration-order-from-the-name.md) | Derive a module's schema and migration order from its name | Accepted |
| [0004](./module-generator/0004-one-boundary-suite-scanning-every-module.md) | Enforce the boundary rules in one suite that scans every module | Accepted |
| [0005](./module-generator/0005-refuse-to-serve-without-a-module.md) | Refuse to serve traffic without a module, and exempt the migration pass | Accepted |

## Orders write side

Decisions about the first version of the Orders module. Files are in `orders/`.

| ADR | Title | Status |
|---|---|---|
| [0001](./orders/0001-dispatch-domain-events-from-a-savechanges-interceptor.md) | Dispatch domain events from a shared-kernel SaveChanges interceptor | Accepted in part. The dispatch point stands. Recording a handler's failure is superseded by [catalog-orders ADR-0004](./catalog-orders/0004-fail-the-request-from-a-host-exception-handler-when-a-domain-event-handler-fails.md) on 2026-12-22 |
| [0002](./orders/0002-key-retry-safety-on-a-unique-caller-reference.md) | Key retry-safety on a unique caller reference, with the index as the race backstop | Superseded by [catalog-orders ADR-0006](./catalog-orders/0006-accept-duplicate-placement-without-a-caller-reference.md) on 2026-12-22 |
| [0003](./orders/0003-refuse-the-losing-transition-with-xmin.md) | Refuse the losing transition with xmin rather than retrying it | Superseded by [catalog-orders ADR-0007](./catalog-orders/0007-accept-racing-moves-without-a-concurrency-token.md) on 2026-12-22 |
| [0004](./orders/0004-map-order-lines-as-an-owned-collection.md) | Map order lines as an owned collection the order alone can reach | Accepted |
| [0005](./orders/0005-carry-order-lines-on-order-placed-only.md) | Carry the order's lines on OrderPlaced only | Accepted |
| [0006](./orders/0006-expose-queryables-from-the-shared-repository.md) | Expose tracked and untracked queryables from the shared repository | Accepted |
