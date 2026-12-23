---
type: C4 Container
title: Application database
status: stable
groma:
  id: application-database
  parent: modular-monolith
  technology: PostgreSQL
  color: yellow
  icon: database
description: Stores every module's data, with one schema per module.
---

One database shared by all modules. Each module owns one schema, including its own migrations-history table. No module reads another module's tables, and no foreign key crosses a schema: referential integrity between modules is the application's job.
