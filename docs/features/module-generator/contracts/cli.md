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

### Where it runs

Linux, macOS and Windows. On Windows the shell is Git Bash or WSL: this is a shell script, not a
PowerShell one. It needs a shell and the .NET SDK and nothing else — it shells out only to
`basename`, `cat`, `cp`, `dirname`, `find`, `grep`, `mkdir`, `mktemp`, `rm`, `rmdir`, `sed`,
`sort`, `touch`, `tr` and `dotnet`.

The verification scripts beside it are not part of this contract and need a POSIX environment.

## Name rules

Rejected before anything is written:

| Rule | Origin |
|---|---|
| Empty | AC-05 |
| Does not match one capitalised word optionally followed by capitalised words and digits | AC-05 |
| Is a name the platform reserves for itself | AC-05 |
| Differs only in capitalisation from an existing module — the schema is the name lower-cased, so these collide | AC-05, ADR-0003 |

## Collision check

Five places are checked before any file is written. Any one of them holding the name stops the
run, even when the others do not, and the message names exactly the one that collided.

| Site | Origin |
|---|---|
| The module's own folder | AC-06 |
| The solution's list of projects | AC-06 |
| The host's declared dependencies | AC-06 |
| The module's solution filter, `solution-filters/<Name>.slnf` | AC-06, AC-14 |
| The module's folder in the shared wire contract | AC-06 |

AC-06 names the first three; the generator also writes the last two, so it refuses them on the
same terms. The solution and the host are matched without regard to capitalisation, because the
schema is the name lower-cased.

## Exit codes

| Code | Meaning | Checkout afterwards | Origin |
|:---:|---|---|---|
| `0` | The module was created and wired in | Contains the new module | AC-01 |
| `2` | The name broke a rule; the rule is named | Unchanged — nothing was written | AC-05 |
| `3` | The name collided; the colliding site is named | Unchanged — nothing was written | AC-06 |
| `4` | A step did not take effect; the step is named | Restored — the module folder, the solution entry, the host dependency, the solution filter and the module's folder in the shared wire contract are all undone | AC-07 |
| `5` | The same, but the rollback could not finish | **Partly restored.** The message names what is still there; restore those paths by hand (`git checkout`) | AC-07 |

A non-zero exit never reports success. Codes 2 and 3 stop before anything is written; code 4 stops
after writing and leaves the checkout as it was. Code 5 is the one case that leaves work for the
author, which is why it is a code of its own: a caller reading only the exit status can tell a
restored checkout from one that needs a hand.

**What "restored" covers.** Tracked source. No build output is recorded or put back, because the
generator builds nothing: it writes files, edits the solution with `dotnet sln add` and edits one
project file with `dotnet add reference`, and none of those restores or compiles. Creating the
module's initial migration was the one step that built the host, and it is the author's job now.

A rollback therefore leaves the author's own `bin/` and `obj/` untouched rather than restoring
them — which is the same guarantee, reached by not touching them. Neither is tracked, so a
rollback that destroyed them could not be undone with `git checkout`, and the rollback suite
asserts they come through a failed run exactly as they were.

## Output on success

Printed when the run succeeds, in this order:

| Element | Origin |
|---|---|
| Every file created, by path — the module's projects, its tests, and its solution filter | AC-08 |
| Every existing file changed, by path — the solution, and the host's project file | AC-08 |
| The next step — the command that creates the module's first migration, then the command that applies it | AC-08 |
| The elapsed time | AC-08, NFR ≤ 30 s excluding package restore |

One figure, with nothing excluded from it. The §6 target is "≤ 30 s excluding package restore",
and the generator no longer restores packages or builds anything — creating the module's initial
migration was the only step that did — so the whole run is inside the figure and there is nothing
to report apart from it.

The next step is **two** commands, in order, because a generated module has no migration: the
author models their aggregate, creates the module's first migration, and only then applies it.

## Output on failure

The rule that was broken, the site that collided, or the change that did not take effect —
whichever applies — and nothing resembling success. On exit code `4` the output also states that
the checkout was restored, so the author knows no clean-up is theirs. On exit code `5` it names
each path the rollback could not undo, so the author knows exactly which ones are.

## Not in this contract

- No flag disables the example slice. The example is the thing that demonstrates the conventions;
  an author who does not want it deletes it, which their first task says to do.
- No flag chooses which layers to generate. The reference implementation this work was modelled on
  has such flags; a module in this skeleton owns a schema and migrations, so its layers are not
  optional.
- No flag skips the wiring. A module that is created but not wired is the failure this feature
  exists to prevent.
