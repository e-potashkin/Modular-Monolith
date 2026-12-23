---
type: Groma Flow
title: Generate a module
description: One command adds a wired module, or leaves the checkout as it was.
groma:
  id: generate-a-module
---

The module author names the module and, when needed, its entity. The script creates the module from the template and makes the host depend on it, so the host discovers it at the next start. The author then replaces the sample code, designs the schema and creates the first migration, which the generator deliberately does not write.

## Steps

| From | To | Action |
| --- | --- | --- |
| [Module author](../actors/module-author.md "module-author") | [Module creation script](../systems/modular-monolith/containers/module-generator/components/module-creation-script.md "module-creation-script") | Run the command with a module name |
| [Module creation script](../systems/modular-monolith/containers/module-generator/components/module-creation-script.md "module-creation-script") | [Module template](../systems/modular-monolith/containers/module-generator/components/module-template.md "module-template") | Create the projects, tests, wire contracts and solution filter |
| [Module creation script](../systems/modular-monolith/containers/module-generator/components/module-creation-script.md "module-creation-script") | [Host composition root](../systems/modular-monolith/containers/api-host/components/host-composition-root.md "host-composition-root") | Add the module to the host project references, then verify the wiring |
