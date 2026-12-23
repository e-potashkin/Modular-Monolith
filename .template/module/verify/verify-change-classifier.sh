#!/usr/bin/env bash
# Checks .github/scripts/classify-changes.sh, which decides which CI jobs a change needs.
#
# It is exclusion-based on purpose, so the cases that matter most are the ones where a job must
# NOT be skipped: a shared-kernel change with the template untouched is the failure US-05/AC-09
# exists for, and an unrecognised path must run everything.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
REPO="$(cd "$HERE/../../.." && pwd -P)"
SCRIPT="$REPO/.github/scripts/classify-changes.sh"

fail() { echo "verify-change-classifier.sh FAILED: $*" >&2; exit 1; }
step() { echo "==> $*"; }

[ -f "$SCRIPT" ] || fail "$SCRIPT does not exist"

# expect <code> <generator> <path>...
expect() {
  local want_code="$1" want_gen="$2"; shift 2
  local out code gen
  out="$(bash "$SCRIPT" "$@")" || fail "the classifier exited non-zero for: $*"
  code="$(printf '%s\n' "$out" | sed -n 's/^code=//p')"
  gen="$(printf '%s\n' "$out" | sed -n 's/^generator=//p')"
  [ "$code" = "$want_code" ] \
    || fail "code=$code, expected $want_code for: $*"
  [ "$gen" = "$want_gen" ] \
    || fail "generator=$gen, expected $want_gen for: $*"
  echo "    ok: code=$code generator=$gen <- $*"
}

step "A shared-kernel change runs the generator checks, though the template is untouched (AC-09)"
expect true true src/SharedKernel/ModularMonolith.SharedKernel.Api/Modules/ModuleRegistry.cs

step "A host change runs everything"
expect true true src/Host/ModularMonolith.Host/Program.cs

step "A template change runs everything"
expect true true .template/module/content/src/Modules/ModuleName/README.md
expect true true .template/module/create-module.sh

step "A build-configuration change runs everything"
expect true true Directory.Packages.props
expect true true .editorconfig
expect true true global.json
expect true true StyleCop.ruleset

step "A workflow change runs everything, because verify-ci-job.sh reads the workflow"
expect true true .github/workflows/ci.yml
expect true true .github/scripts/classify-changes.sh

step "The shared wire contract runs everything"
expect true true shared/ModularMonolith.Contracts/ModularMonolith.Contracts.csproj
expect true true shared/ModularMonolith.Contracts/Orders/Requests/PlaceOrderRequest.cs

step "The repository's own tests run everything"
expect true true tests/ModularMonolith.ArchitectureTests/ModuleBoundaryTests.cs

step "One module's own code builds and tests, but needs no generator check"
expect true false src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs
expect true false \
  src/Modules/Orders/ModularMonolith.Modules.Orders.Domain/Entities/Order.cs \
  src/Modules/Orders/tests/ModularMonolith.Modules.Orders.UnitTests/PlaceOrderTests.cs

step ".gitattributes is not prose: it is what keeps the scripts runnable on Windows"
expect true true .gitattributes

step "A feature's published contract is a build input, because a test reads it"
expect true false docs/features/orders-write-side/contracts/openapi.yaml
expect true false docs/features/module-generator/contracts/cli.md
expect true false \
  docs/features/orders-write-side/contracts/openapi.yaml \
  docs/features/orders-write-side/spec.md

step "AGENTS.md and the rule files are build inputs, because the architecture suite reads them"
expect true false AGENTS.md
expect true false .claude/rules/testing.md
expect true false .claude/rules/system-design.md README.md

step "Prose and editor settings reach no build"
expect false false .claude/settings.json
expect false false README.md
expect false false .gitignore
expect false false docs/architecture-map.md
expect false false docs/adr/0001-one-deployable-several-modules.md .vscode/settings.json
expect false false docs/features/orders-write-side/spec.md
expect false false docs/features/orders-write-side/sad.md

step "The architecture map and the task board reach no build, because nothing in the build reads them"
expect false false .groma/project.md
expect false false .groma/config.json
expect false false .groma/systems/modular-monolith/containers/api-host/components/place-order.md
expect false false backlog/config.yml
expect false false "backlog/tasks/task-1 - Example.md" .groma/index.md
expect true false .groma/project.md AGENTS.md
expect true true backlog/config.yml src/Host/ModularMonolith.Host/Program.cs

step "One unrecognised path in the set runs everything"
expect true true README.md src/SharedKernel/Anything.cs
expect true true docs/architecture-map.md Dockerfile
expect true true src/Modules/Orders/Order.cs src/SharedKernel/Anything.cs

step "A path the rules do not name runs everything, rather than silently skipping"
expect true true some/new/top-level/thing.cs
expect true true NuGet.config
expect true true ModularMonolith.slnx

step "A rename counts under its old path too, so moving a build input into docs/ runs the tests"
# The workflow's own command runs here, not a copy of it: the flag that lists both paths is what
# this step checks.
LIST_CMD="$(sed -n 's/^ *\(git diff --name-only .*\) > changed\.txt$/\1/p' "$REPO/.github/workflows/ci.yml")"
[ -n "$LIST_CMD" ] || fail "test setup: ci.yml no longer lists the changed paths with git diff --name-only"
SCRATCH="$(mktemp -d "${TMPDIR:-/tmp}/verify-change-classifier.XXXXXX")"
trap 'rm -rf "$SCRATCH"' EXIT
scratch_git() { git -C "$SCRATCH" -c user.name=verify -c user.email=verify@example.invalid -c commit.gpgsign=false "$@"; }
scratch_git init -q
scratch_git config diff.renames true
mkdir "$SCRATCH/docs"
cp "$REPO/AGENTS.md" "$SCRATCH/AGENTS.md"
scratch_git add -A && scratch_git commit -qm base
scratch_git mv AGENTS.md docs/AGENTS.md && scratch_git commit -qm rename
renamed="$(cd "$SCRATCH" && BASE_SHA=HEAD~1 HEAD_SHA=HEAD bash -c "$LIST_CMD")"
out="$(bash "$SCRIPT" <<<"$renamed")"
[ "$(sed -n 's/^code=//p' <<<"$out")" = true ] || fail "a renamed AGENTS.md skips the test job. Listed paths: $renamed"
echo "    ok: both paths of the rename are listed"

step "No changed paths at all runs everything"
expect true true ""
out="$(printf '' | bash "$SCRIPT")"
grep -q '^code=true$' <<<"$out" || fail "empty stdin did not run everything"
grep -q '^generator=true$' <<<"$out" || fail "empty stdin did not run the generator checks"
echo "    ok: an unresolved set runs everything"

step "Paths arrive on stdin as well as in arguments"
out="$(printf 'src/Modules/Orders/Order.cs\n' | bash "$SCRIPT")"
grep -q '^generator=false$' <<<"$out" \
  || fail "stdin form did not classify a module-only change"
echo "    ok: stdin form agrees with the argument form"

echo "verify-change-classifier.sh PASSED"
