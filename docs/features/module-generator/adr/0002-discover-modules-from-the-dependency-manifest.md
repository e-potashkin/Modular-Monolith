---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-11-27"
feature_size: "M"
ticket: ""
---

# 0002 — Discover modules from the dependency manifest instead of an explicit list

- **Status:** Accepted
- **Date:** 2026-11-27
- **Deciders:** Eugene Potashkin

## Context

The host holds `Assembly[] moduleAssemblies = []` and passes it explicitly, which both the rule
set and the code describe as deliberate: `AGENTS.md` says "the host passes module assemblies
explicitly; nothing self-registers", and `ModuleRegistry.cs` says "nothing registers itself by
accident". Generating a module would mean editing that array
mechanically. The array is empty today, so the only text a generator could anchor on exists
exactly once and disappears after the first module — and an edit that silently matches nothing
leaves a module that is wired everywhere except where it counts.

## Decision drivers

- §1's first quality goal: a generated module is discovered and routed, or the command fails. An
  edit that can silently do nothing defeats it.
- The strategy in §4: remove the edit rather than automate it.
- `TreatWarningsAsErrors` and the formatting gate mean any text inserted into a C# file must also
  satisfy the style rules, which a text-matching wrapper cannot guarantee.
- The reversal must not become blanket self-registration; the skeleton's reason for the explicit
  array — that nothing joins the host by accident — is still a good reason.

## Considered options

1. **Keep the explicit array** and have the generator edit it as text.
2. **Scan loaded assemblies plus every library file beside the host**, as the reference
   implementation this work was modelled on does.
3. **Read the host's own assembly references** through reflection on the entry assembly.
4. **Read the dependency manifest the build emits**, filtered by the module naming convention.

## Decision outcome

**Chosen:** Option 4. A module is found only when the host declares a dependency on it, so nothing
joins by accident and the skeleton's original reason survives; what goes away is the hand-edited
list. Creating a module then changes one project file, through `dotnet add reference`, instead of
a C# array through text matching.

Options 2 and 3 were measured rather than argued about. A probe built a host with a project
reference to a module whose types the host never uses, then asked each mechanism to find it:

| Mechanism | Found it |
|---|---|
| The entry assembly's references (option 3) | no — the compiler omits a reference whose types are unused |
| Loaded assemblies (option 2, first half) | no — nothing had loaded it yet |
| The dependency manifest (option 4) | yes |

Option 3 therefore misses a correctly wired module. Option 2's first half misses it too, which is
why the reference implementation adds a scan of the files beside the host — a workaround that
loads whatever happens to be in the folder and does not survive single-file publishing or
trimming. Option 1 keeps the failure this decision exists to remove.

## Consequences

**Positive**
- Creating a module edits no C# file. The host's project file gains one reference, applied by the
  SDK's own command and verifiable by reading it back.
- A module is still only found when the host declares it, so the explicit-registration principle
  survives in a narrower form.
- Discovery is deterministic and does not depend on what has been loaded or what is in a folder.

**Negative**
- `AGENTS.md`, the architecture map and the module registry's own documented rationale all state
  the previous rule and must be corrected in the same change.
- Discovery now depends on the naming convention `*.Modules.*`. A module project named outside it
  is invisible, and nothing but this ADR says so.
- Reading the manifest requires a dependency on the package that models it.
