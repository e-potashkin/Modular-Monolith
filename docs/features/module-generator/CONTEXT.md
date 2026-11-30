---
status: current
updated_at: "2026-11-27"
scope: feature
---

# CONTEXT — module-generator

Feature-scoped glossary. Terms defined here win over the repository-wide glossary for this
feature only.

## Glossary

### Roles

- **Module author** — a developer adding a new module to a service built from this skeleton.
  They know the domain they are modelling; they do not necessarily know this skeleton's
  conventions. They are the generator's primary user.
- **Skeleton maintainer** — a developer changing the SharedKernel, the host or the build
  configuration of this repository. Their changes are what makes a generator go stale.
- **Continuous integration** — the automated pass that builds the solution and runs the tests on
  every change. It is an actor here because the generator is exercised by it, not only by people.

### Terms

- **Module** — one bounded context inside the monolith. It owns a database schema, its own
  migrations, and five projects: domain, application, infrastructure, presentation and the
  contract other modules may use. See AGENTS.md.
- **Generator** — the thing being specified: the template plus the command that drives it.
- **Generated module** — the module folder and projects the generator produces, before the module
  author has written any domain code of their own.
- **Vertical slice** — one example that passes through every layer of a generated module: an
  entity, a command and its handler, a stored row, and one endpoint reaching it. It exists to
  demonstrate the conventions and to prove the wiring works.
- **Wiring** — the two changes a new module needs outside its own folder: listing its projects in
  the solution, and making the host depend on it. Both are made with the platform's own
  command-line tools rather than by editing text. A module's schema and its migration order are
  derived from its name, so neither is written into a shared file.
- **Boundary suite** — the repository-wide tests that scan every module present and assert the
  rules a module must not break. Written once, not generated per module, so a module written by
  hand is covered too.
- **Solution filter** — a saved subset of the solution a developer can open instead of the whole
  thing. A generated module's filter holds that module, the shared kernel, the host and the
  module's own tests.
- **Reserved name** — a module name the generator refuses because the platform already uses it.
- **Drift** — the state where the generator still runs but produces a module that no longer
  matches the skeleton, because the skeleton changed and the template did not.
