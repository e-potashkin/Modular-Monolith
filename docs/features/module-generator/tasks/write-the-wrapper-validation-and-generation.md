---
id: T9
title: "Write the wrapper's validation, collision check and generation"
layer: "app"
deps: ["T8"]
blocks: ["T10"]
acs: ["AC-05", "AC-06"]
files_hint: [".template/module/create-module.sh"]
owner: "Eugene Potashkin"
estimate: "M"
context_budget: "M"
status: "todo"
step: ""
---

# T9 — Write the wrapper's validation, collision check and generation

## Place in the sequence

- **Blocked by:** T8 — Write the template manifest and its symbols · **Blocks:** T10 — Write the wrapper's wiring, verification and rollback · **Wave:** 5 — needs the manifest from T8.
- **Lane:** shares the wrapper script with T10 and T11 — serialized.

## Why (user story)

> **As a** module author
> **I want** the generator to refuse, and change nothing at all, when the name I chose is already
> taken or is not a legal module name
> **So that** a mistake costs me a message rather than a manual clean-up
>
> — `spec.md §4, US-03, verbatim` · full text: [spec.md](../spec.md)

Stops a bad run before anything is written, which is what makes the refusal costless.

## Inlined context

> Rejected before anything is written: empty; not one capitalised word optionally followed by capitalised words and digits; a reserved name; a name differing only in capitalisation from an existing module.
>
> — `contracts/cli.md §Name rules, abridged` · full text: [cli.md](../contracts/cli.md)

> Three places are checked before any file is written: the module's own folder, the solution's list of projects, and the host's declared dependencies.
>
> — `contracts/cli.md §Collision check, verbatim` · full text: [cli.md](../contracts/cli.md)

> **Hard rule:** Exit `2` and `3` stop before writing; the checkout is unchanged.
>
> — `contracts/cli.md §Exit codes, abridged` · full text: [cli.md](../contracts/cli.md)

**Fallback:** insufficient or contradicted by the code → read the named file in full
([spec.md](../spec.md) · [sad.md](../sad.md) · [data-model.md](../data-model.md) ·
[cli.md](../contracts/cli.md) · [openapi.yaml](../contracts/openapi.yaml) · [adr/](../adr/)) and follow it. Do not guess.

## Data delta

No DB changes.

## API contract

- Command: `create-module <Name> [--entity <EntityName>]`; exit `2` invalid name, `3` collision.

— `contracts/cli.md §Command, §Exit codes, abridged` · full text: [cli.md](../contracts/cli.md)

## Acceptance criteria

### AC-05 — invalid input

> **Given** a module author who supplies a name that is empty, that is not one capitalised word
> possibly joined with further capitalised words and digits, that is one of the names the platform
> reserves for itself, or that differs only in capitalisation from a module that already exists —
> which collides, because a module's schema is its name lower-cased
> **When** they run the generator
> **Then** the generator stops before writing anything, states which rule the name broke, and leaves
> the checkout exactly as it was
>
> — `spec.md §5, AC-05, verbatim` · full text: [spec.md](../spec.md)

### AC-06 — invalid input, a collision in the wiring

> **Given** a checkout where any one of the three places a module can already be present holds that
> name — its own folder, the solution's list of projects, or the host's declared dependencies —
> even when the other two do not
> **When** the module author runs the generator for that name
> **Then** the generator stops before writing anything and names which of the three collided
>
> — `spec.md §5, AC-06, verbatim` · full text: [spec.md](../spec.md)

## Checklist

- [ ] Parse the positional name and the `--entity` option
- [ ] Validate the name against the grammar, the reserved list, and a case-insensitive comparison with existing modules
- [ ] Check all three collision sites and name which one collided
- [ ] Install the template if it is not installed, then instantiate it
- [ ] Exit 2 and 3 without writing anything

## Edge cases

| Case | Behaviour |
|---|---|
| Case-only difference from an existing module | Refused — the schema is the lower-cased name, so they would collide |
| A reserved name such as the platform schema's | Refused, naming the rule |
| Folder absent but the host already declares the dependency | Refused — any one of the three sites is enough |

## Definition of Done

- [ ] A test runs the wrapper against each refusal case and asserts the working tree is byte-identical afterwards
- [ ] Each refusal names the rule or the colliding site
- [ ] Exit codes match the CLI contract
- [ ] every Hard Rule inlined above still holds
- [ ] lint + vet clean
