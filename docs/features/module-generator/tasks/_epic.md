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
    T4["T4 wiring"]
    T5["T5 tests"]
    T6["T6 app"]
    T7["T7 domain"]
    T8["T8 app"]
    T9["T9 app"]
    T10["T10 app"]
    T11["T11 app"]
    T12["T12 migration"]
    T13["T13 tests"]
    T14["T14 docs"]
    T15["T15 wiring"]
    T1 --> T2
    T2 --> T3
    T3 --> T4
    T2 --> T5
    T2 --> T6
    T6 --> T7
    T6 --> T8
    T8 --> T9
    T9 --> T10
    T10 --> T11
    T7 --> T12
    T11 --> T13
    T12 --> T13
    T4 --> T14
    T5 --> T15
    T13 --> T15
    T14 --> T15
```

## Tasks

See [tracker.md](./tracker.md) for status. Machine contract: [tasks.json](../tasks.json).

| # | Task | Layer | Blocked by | DoD (short) |
|---|---|---|---|---|
| T1 | Rename the host project and move its tests beside it | wiring | — | Layout is correct before the template encodes it |
| T2 | Replace the module contract with an instance interface and a base class | wiring | T1 | Two hosts in one process no longer share a registry |
| T3 | Discover modules from the dependency manifest | wiring | T2 | A referenced-but-unused module is discovered |
| T4 | Refuse to serve traffic without a module, and exempt the migration pass | wiring | T3 | Serving refuses with no module; migrating does not |
| T5 | Add the module boundary rules and the wiring-completeness rule | tests | T2 | Each rule fails against a deliberately broken fixture |
| T6 | Write the template's module skeleton — the five projects and their tests | app | T2 | Generated projects build and satisfy the style rules |
| T7 | Write the template's example vertical slice | domain | T6 | The example builds and returns a result, never throws |
| T8 | Write the template manifest and its symbols | app | T6 | The template instantiates with and without --entity |
| T9 | Write the wrapper's validation, collision check and generation | app | T8 | Every refusal leaves the tree byte-identical |
| T10 | Write the wrapper's wiring, verification and rollback | app | T9 | A failed wiring change restores the checkout |
| T11 | Emit a solution filter for each generated module | app | T10 | The filter builds one module and excludes the rest |
| T12 | Produce the generated module's initial migration | migration | T7 | The migration applies and reverts against a container |
| T13 | Add the generate-and-build job to continuous integration | tests | T11, T12 | The job fails when the shared kernel breaks the template |
| T14 | Correct the documents this change invalidates | docs | T4 | No document describes the superseded contract |
| T15 | Produce the Orders module with the generator | wiring | T5, T13, T14 | Orders exists, produced by the generator, and boots |

## Risks / Hard rules

- `TreatWarningsAsErrors` and `EnforceCodeStyleInBuild` are on, and CI runs
  `dotnet format --verify-no-changes`. Generated code that does not satisfy `.editorconfig` fails
  the build — `sad.md` §2.
- The template's sources are excluded from the solution, so nothing compiles or formats them.
  T13's job is the only thing that catches drift — `sad.md` §11.
- T1 through T4 change the host and the shared kernel's module contract, so this epic is not
  parallel-safe with any other roadmap step and takes a wave of its own — `sad.md` §11.
- A module never reads another module's tables, and there are no cross-schema foreign keys.
  T5 is what makes that enforceable — `CLAUDE.md`.
- Migrations must be backward compatible: expand first, contract later — `CLAUDE.md`.
- The rollback in T10 removes only what it recorded creating or changing. It must never delete by
  pattern — `sad.md` §11.
