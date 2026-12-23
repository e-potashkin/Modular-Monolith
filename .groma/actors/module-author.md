---
type: C4 Actor
title: Module author
description: Adds modules to a service built from the skeleton.
status: stable
groma:
  id: module-author
  color: pink
  icon: developer
---

An engineer who generates a module, replaces the sample with a real use case and creates its first migration. The module folder and its host references should be the only things that change.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [Module author](module-author.md "module-author") | [Module creation script](../systems/modular-monolith/containers/module-generator/components/module-creation-script.md "module-creation-script") | Generates a module | ./new-module |
