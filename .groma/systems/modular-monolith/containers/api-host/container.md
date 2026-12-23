---
type: C4 Container
title: API host
status: stable
groma:
  id: api-host
  parent: modular-monolith
  technology: ASP.NET Core on .NET 11
  color: blue
  icon: server
description: Runs every module in one process, or applies their migrations and exits.
---

The single application process. By default it serves the HTTP API and the health endpoints. Started with the `migrate` argument, the same program applies every module's migrations and exits.

The shared kernel and all modules are libraries loaded into this process. They are not deployed separately. Module boundaries are enforced by architecture tests, not by the runtime.
