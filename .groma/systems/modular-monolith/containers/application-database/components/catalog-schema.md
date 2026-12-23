---
type: C4 Component
title: Catalog schema
status: stable
groma:
  id: catalog-schema
  parent: application-database
  technology: PostgreSQL schema
  color: orange
  icon: table
description: Holds products and the Catalog's migration history.
---

Contains the `products` table, indexed by name and identifier for the paged list. Only the Catalog module reads or writes it.
