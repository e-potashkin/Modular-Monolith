---
type: C4 Component
title: Database connection
description: Accepts connections to the one shared database.
status: stable
groma:
  id: database-connection
  parent: application-database
  technology: PostgreSQL
  color: yellow
  icon: link
---

The single `Postgres` connection that every module context, the migration pass and the readiness probe use. The probe checks that the database as a whole answers; it does not check that any module schema exists or is migrated.
