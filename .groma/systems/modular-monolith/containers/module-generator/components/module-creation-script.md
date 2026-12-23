---
type: C4 Component
title: Module creation script
description: Generates a module, wires it in and undoes a failed run.
status: stable
groma:
  id: module-creation-script
  parent: module-generator
  technology: Bash
  color: pink
  icon: terminal
---

The program behind `./new-module`, in `.template/module/create-module.sh`. It refuses a bad or colliding name before it writes anything. It then instantiates the module template, adds the projects to the solution and adds the module references to the host project.

It reads the solution, the host project and the solution filter back to confirm each change. If a step fails, it restores the checkout. The exit code tells the caller whether the module was created, refused, rolled back or left for repair by hand.

This component owns no file on the map, because no Groma scanner reads shell scripts.

## Relationships

| Source | Target | Description | Technology |
| --- | --- | --- | --- |
| [Module creation script](module-creation-script.md "module-creation-script") | [.template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Api/ModuleNameModule.cs](../../../../../../.template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Api/ModuleNameModule.cs) | Instantiates template | dotnet new |
| [Module creation script](module-creation-script.md "module-creation-script") | [src/Host/ModularMonolith.Host/Program.cs](../../../../../../src/Host/ModularMonolith.Host/Program.cs) | Adds module references | dotnet add reference |
