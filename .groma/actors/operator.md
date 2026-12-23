---
type: C4 Actor
title: Operator
description: Migrates the database and runs the service.
status: stable
groma:
  id: operator
  color: blue
  icon: admin
---

Runs the migration pass before a new version serves traffic, and needs it to fail loudly when a module did not migrate. The local Docker Compose stack plays this role with a one-shot `migrate` container.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [Operator](operator.md "operator") | [Host composition root](../systems/modular-monolith/containers/api-host/components/host-composition-root.md "host-composition-root") | Runs the service | .NET process |
