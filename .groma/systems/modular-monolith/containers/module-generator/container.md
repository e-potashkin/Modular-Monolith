---
type: C4 Container
title: Module generator
status: stable
groma:
  id: module-generator
  parent: modular-monolith
  technology: Bash and the .NET template engine
  color: pink
  icon: crate
description: Creates a new module and wires it into the solution and the host.
---

A command-line tool that a module author runs as `./new-module <Name> [--entity <EntityName>]`. The creation script does the work, and the template supplies the source it copies. It runs in a checkout at development time and is not part of the deployed service.
