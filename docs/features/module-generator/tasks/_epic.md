# Epic — module-generator

> **Spec:** [spec.md](../spec.md) · **Design:** [sad.md](../sad.md) · **Data model:** [data-model.md](../data-model.md) · **API:** [cli.md](../contracts/cli.md), [openapi.yaml](../contracts/openapi.yaml) · **ADRs:** [adr/](../adr/)

## Goal

One command creates a module that builds, boots, migrates and is already wired in, and the
conventions the skeleton records in prose become code a generated module carries and tests
enforce. The generator proves itself by producing the Orders module, and continuous integration
regenerates a throwaway module on every run so it breaks the change that broke it.

## Scope

- **In:** the module contract and its discovery, the boundary suite, the template and its wrapper,
  the generated example slice and its migration, the CI drift job, the document corrections, and
  the Orders module the generator produces.
- **Out:** the use-case template (roadmap step 7); the Orders domain itself — its aggregate,
  domain events and real endpoints — which is roadmap step 4; removing or renaming a module.

## Task map

```mermaid
flowchart LR
    T1["T1 wiring"]
    T2["T2 wiring"]
    T3["T3 wiring"]
    T4["T4 tests"]
    T5["T5 app"]
    T6["T6 domain"]
    T7["T7 app"]
    T8["T8 app"]
    T9["T9 app"]
    T10["T10 app"]
    T11["T11 migration"]
    T12["T12 tests"]
    T13["T13 docs"]
    T14["T14 wiring"]
    T1 --> T2
    T2 --> T3
    T1 --> T4
    T1 --> T5
    T5 --> T6
    T5 --> T7
    T7 --> T8
    T8 --> T9
    T9 --> T10
    T6 --> T11
    T10 --> T12
    T11 --> T12
    T3 --> T13
    T4 --> T14
    T12 --> T14
    T13 --> T14
```

## Tasks

See [tracker.md](./tracker.md) for status. Machine contract: [tasks.json](../tasks.json).

| # | Task | Layer | Blocked by | DoD (short) |
|---|---|---|---|---|
| T1 | Replace the module contract with an instance interface and a base class | wiring | — | Two hosts in one process no longer share a registry |
| T2 | Discover modules from the dependency manifest | wiring | T1 | A referenced-but-unused module is discovered |
| T3 | Refuse to serve traffic without a module, and exempt the migration pass | wiring | T2 | Serving refuses with no module; migrating does not |
| T4 | Add the module boundary rules and the wiring-completeness rule | tests | T1 | Each rule fails against a deliberately broken fixture |
| T5 | Write the template's module skeleton — the five projects and their tests | app | T1 | Generated projects build, with tests inside the module |
| T6 | Write the template's example vertical slice | domain | T5 | The example builds and returns a result, never throws |
| T7 | Write the template manifest and its symbols | app | T5 | The template instantiates with and without --entity |
| T8 | Write the wrapper's validation, collision check and generation | app | T7 | Every refusal leaves the tree byte-identical |
| T9 | Write the wrapper's wiring, verification and rollback | app | T8 | A failed wiring change restores the checkout |
| T10 | Emit a solution filter for each generated module | app | T9 | The filter builds one module and excludes the rest |
| T11 | Produce the generated module's initial migration | migration | T6 | The migration applies and reverts against a container |
| T12 | Add the generate-and-build job to continuous integration | tests | T10, T11 | The job fails when the shared kernel breaks the template |
| T13 | Correct the documents this change invalidates | docs | T3 | No document describes the superseded contract |
| T14 | Produce the Orders module with the generator | wiring | T4, T12, T13 | Orders exists, produced by the generator, and boots |

## Risks / Hard rules

- `TreatWarningsAsErrors` and `EnforceCodeStyleInBuild` are on, and CI runs
  `dotnet format --verify-no-changes`. Generated code that does not satisfy `.editorconfig` fails
  the build — `sad.md` §2.
- The template's sources are excluded from the solution, so nothing compiles or formats them.
  T13's job is the only thing that catches drift — `sad.md` §11.
- T1 through T3 change the host and the shared kernel's module contract, so this epic is not
  parallel-safe with any other roadmap step and takes a wave of its own — `sad.md` §11.
- Nothing existing moves. A module keeps its tests inside its own folder; the host's and the
  shared kernel's stay in the repository's shared test folder. T5 builds that into the template
  and T13 writes the rule down, so the repository states which convention applies where.
- A module never reads another module's tables, and there are no cross-schema foreign keys.
  T5 is what makes that enforceable — `CLAUDE.md`.
- Migrations must be backward compatible: expand first, contract later — `CLAUDE.md`.
- The rollback in T10 removes only what it recorded creating or changing. It must never delete by
  pattern — `sad.md` §11.
