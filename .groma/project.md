---
type: Groma Project
title: Modular Monolith
groma:
  profile: architecture
description: 'A reusable .NET skeleton: one deployable application, several independent modules, strict boundaries between them.'
---

A starting point for a new service. It supplies the plumbing every module needs, a generator that adds a wired module, and two worked example modules: Catalog and Orders. The rules behind the boundaries are in AGENTS.md, and the reasoning is in docs/adr/.

The skeleton deliberately has no authentication scheme, no tenancy and no message broker. A service built from it brings its own.
