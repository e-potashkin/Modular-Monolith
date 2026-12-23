---
type: Groma Flow
title: Migrate the database
description: One pass brings every module schema up to date before the service runs.
groma:
  id: migrate-the-database
---

The operator starts the host with the `migrate` argument. The pass visits the modules by declared order and then by name, so today the Catalog comes before Orders. If the first module fails, the pass stops. If a later one fails, the pass continues, and the process still exits non-zero.

## Steps

| From | To | Action |
| --- | --- | --- |
| [Operator](../actors/operator.md "operator") | [Host composition root](../systems/modular-monolith/containers/api-host/components/host-composition-root.md "host-composition-root") | Start the host with the migrate argument |
| [Host composition root](../systems/modular-monolith/containers/api-host/components/host-composition-root.md "host-composition-root") | [Module system](../systems/modular-monolith/containers/api-host/components/module-system.md "module-system") | Find the modules, which register their migration targets |
| [Host composition root](../systems/modular-monolith/containers/api-host/components/host-composition-root.md "host-composition-root") | [Migration pass](../systems/modular-monolith/containers/api-host/components/migration-pass.md "migration-pass") | Run the pass instead of serving |
| [Migration pass](../systems/modular-monolith/containers/api-host/components/migration-pass.md "migration-pass") | [Catalog persistence](../systems/modular-monolith/containers/api-host/components/catalog-persistence.md "catalog-persistence") | Apply the Catalog migrations first |
| [Catalog persistence](../systems/modular-monolith/containers/api-host/components/catalog-persistence.md "catalog-persistence") | [Catalog schema](../systems/modular-monolith/containers/application-database/components/catalog-schema.md "catalog-schema") | Change the schema and record its history |
| [Migration pass](../systems/modular-monolith/containers/api-host/components/migration-pass.md "migration-pass") | [Orders persistence](../systems/modular-monolith/containers/api-host/components/orders-persistence.md "orders-persistence") | Apply the Orders migrations next |
| [Orders persistence](../systems/modular-monolith/containers/api-host/components/orders-persistence.md "orders-persistence") | [Orders schema](../systems/modular-monolith/containers/application-database/components/orders-schema.md "orders-schema") | Change the schema and record its history |
