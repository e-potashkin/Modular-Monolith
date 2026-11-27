---
status: Draft
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-11-27"
surface: cli
---

# CLI contract — module generator

The generator's external interface. Derived from `spec.md` §5 acceptance criteria and the flow in
`sad.md` §6 flow 1 — not written by hand.

## Command

```
create-module <Name> [--entity <EntityName>]
```

Installed and invoked through the repository's wrapper script. The wrapper installs the template
if it is not already installed, so the install is inside this one command rather than a step the
author performs first.

## Arguments

| Argument | Required | Default | Meaning | Origin |
|---|:---:|---|---|---|
| `<Name>` | yes | — | The module's name. One capitalised word, optionally followed by further capitalised words and digits | AC-05 |
| `--entity <EntityName>` | no | `<Name>` with a trailing `s` removed | The example aggregate's name, when the derived one reads badly | `sad.md` §11, data-model.md |

### Name rules

Rejected before anything is written:

| Rule | Origin |
|---|---|
| Empty | AC-05 |
| Does not match one capitalised word optionally followed by capitalised words and digits | AC-05 |
| Is a name the platform reserves for itself | AC-05 |
| Differs only in capitalisation from an existing module — the schema is the name lower-cased, so these collide | AC-05, ADR-0003 |

## Collision check

Three places are checked before any file is written. Any one of them holding the name stops the
run, even when the other two do not.

| Site | Origin |
|---|---|
| The module's own folder | AC-06 |
| The solution's list of projects | AC-06 |
| The host's declared dependencies | AC-06 |

## Exit codes

| Code | Meaning | Checkout afterwards | Origin |
|:---:|---|---|---|
| `0` | The module was created and wired in | Contains the new module | AC-01 |
| `2` | The name broke a rule; the rule is named | Unchanged — nothing was written | AC-05 |
| `3` | The name collided; the colliding site is named | Unchanged — nothing was written | AC-06 |
| `4` | A wiring change did not take effect; the change is named | Restored — the module folder, the solution entry, the host dependency and the solution filter are all undone | AC-07 |

A non-zero exit never reports success, and never leaves a half-made module. Codes 2 and 3 stop
before writing; code 4 stops after writing and rolls back.

## Output on success

Printed when the run succeeds, in this order:

| Element | Origin |
|---|---|
| Every file created, by path — the module's projects, its tests, and its solution filter | AC-08 |
| Every existing file changed, by path — the solution, and the host's project file | AC-08 |
| The elapsed time | AC-08, NFR ≤ 30 s excluding package restore |

## Output on failure

The rule that was broken, the site that collided, or the change that did not take effect —
whichever applies — and nothing resembling success. On exit code `4`, the output also states that
the checkout was restored, so the author knows no clean-up is theirs.

## Not in this contract

- No flag disables the example slice. The example is the thing that demonstrates the conventions;
  an author who does not want it deletes it, which their first task says to do.
- No flag chooses which layers to generate. The reference implementation this work was modelled on
  has such flags; a module in this skeleton owns a schema and migrations, so its layers are not
  optional.
- No flag skips the wiring. A module that is created but not wired is the failure this feature
  exists to prevent.
