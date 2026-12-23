---
type: C4 System
title: Modular Monolith
status: stable
groma:
  id: modular-monolith
  color: blue
  icon: blocks
description: Serves the Catalog and Orders modules from one process and one database.
---

One deployable application that hosts independent modules. API clients manage products and place orders over HTTP. Operators migrate and run the service. Module authors generate new modules into it.

Each module owns its domain, its endpoints and its PostgreSQL schema. A module reaches another module in two ways only: a synchronous service contract, or an in-memory module event. Orders depends on the Catalog in both ways. The Catalog knows nothing about Orders.
