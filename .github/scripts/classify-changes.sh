#!/usr/bin/env bash
# Decides which CI jobs a change needs, from the paths it touches.
#
# The rule is EXCLUSION, never inclusion: every job runs unless the change provably cannot reach
# it. A path this script does not recognise runs everything, so adding a directory can never
# silently switch a job off.
#
# Usage: classify-changes.sh [<changed path>...]
#   With no arguments it reads the changed paths from stdin, one per line.
#
# Writes two flags to stdout as `name=value` lines, and to $GITHUB_OUTPUT when that is set:
#   code=true|false       the solution must be built and tested
#   generator=true|false  the generator's own checks must run
#
# Why a change to one module does not need the generator checks: those scripts blank every module
# out of their scratch copy before generating a throwaway one, so a module's own code is never in
# the picture. verify-parity.sh is the same shape — it compares a freshly generated module against
# the template, never a tracked one — and it runs unconditionally anyway, because the generator
# pipeline it guards is reachable from more paths than this classifier enumerates.
#
# Why a change to the shared kernel DOES need them: that is the failure US-05 exists for, where
# the template still matches the repository that no longer matches it.
set -euo pipefail

if [ "$#" -gt 0 ]; then
  CHANGED="$(printf '%s\n' "$@")"
else
  CHANGED="$(cat)"
fi

# Nothing resolved: run everything rather than guess.
if [ -z "${CHANGED//[[:space:]]/}" ]; then
  CODE=true
  GENERATOR=true
else
  CODE=false
  GENERATOR=false
  while IFS= read -r path; do
    [ -n "$path" ] || continue
    # Order matters: a shell `case` pattern's * spans slashes, so the narrow rules come first.
    # Anything that reaches the final catch-all runs every job.
    case "$path" in
      # The template, including its own markdown: it is content, not prose.
      .template/*)
        CODE=true
        GENERATOR=true
        ;;
      # One module's own code, its tests and its README. The generator's scripts blank every
      # module out of their scratch copy, so this cannot reach them.
      src/Modules/*)
        CODE=true
        ;;
      # A feature's published contract is a build input, not prose: ContractFidelityTests reads
      # docs/features/example-modules-catalog-orders/contracts/openapi.yaml and fails when it
      # publishes a string the service cannot send. Letting this fall through to the prose rule
      # would skip the test job on exactly the change that test exists to catch. It needs no
      # generator check: those scripts generate a throwaway module and read nothing under docs/.
      docs/features/*/contracts/*)
        CODE=true
        ;;
      # The rule set is prose that a test reads: RetiredTermsTests searches these files for removed
      # machinery and ModuleShapeTests reads the conventions table in AGENTS.md.
      AGENTS.md|.claude/rules/*)
        CODE=true
        ;;
      # Prose and editor settings. They reach no build.
      # .groma/ is the architecture map and backlog/ is the task board. Only their own tools read them.
      docs/*|.claude/*|.vscode/*|.idea/*|.groma/*|backlog/*)
        ;;
      # Any other nested path: the shared kernel, the host, the shared wire contract, the
      # repository's own tests, the workflows, or something this script has never seen.
      */*)
        CODE=true
        GENERATOR=true
        ;;
      # Not prose, despite living beside it: .gitattributes is what keeps the shell scripts LF on
      # a Windows checkout, and a Windows checkout with CRLF scripts cannot run the generator at
      # all. A change to it must run the job that proves the generator still works.
      .gitattributes)
        CODE=true
        GENERATOR=true
        ;;
      # Repository-root prose. Nested markdown was already decided above.
      *.md|LICENSE|.gitignore)
        ;;
      # A root file this script does not name — a build setting, most likely.
      *)
        CODE=true
        GENERATOR=true
        ;;
    esac
  done <<<"$CHANGED"
fi

echo "code=$CODE"
echo "generator=$GENERATOR"

if [ -n "${GITHUB_OUTPUT:-}" ]; then
  {
    echo "code=$CODE"
    echo "generator=$GENERATOR"
  } >>"$GITHUB_OUTPUT"
fi
