#!/usr/bin/env bash
# Generates a module from .template/module/content/ into a scratch copy of the repository,
# then builds it and runs its own tests. The tracked working tree is never written to.
#
# Usage: verify.sh [ModuleName=Sample] [EntityName=<ModuleName without trailing s>]
# Tokens substituted in file contents AND file/folder names, mirroring the template's symbols:
#   ModuleName -> $1      EntityName -> $2
#   modulename -> $1 lower-cased (the module's schema)
#   EntityTableName -> $2 lower-cased and pluralised (the entity's table)
set -euo pipefail

MODULE="${1:-Sample}"
ENTITY="${2:-${MODULE%s}}"
MODULE_SCHEMA="$(printf '%s' "$MODULE" | tr '[:upper:]' '[:lower:]')"
ENTITY_TABLE="$(printf '%s' "$ENTITY" | tr '[:upper:]' '[:lower:]')"
case "$ENTITY_TABLE" in *s) ;; *) ENTITY_TABLE="${ENTITY_TABLE}s" ;; esac
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
TEMPLATE="$(cd "$HERE/.." && pwd -P)"
REPO="$(cd "$HERE/../../.." && pwd)"
CONTENT="$TEMPLATE/content"

fail() { echo "verify.sh FAILED: $*" >&2; exit 1; }
step() { echo "==> $*"; }

[ -d "$CONTENT" ] || fail "template content not found: $CONTENT"
[ -n "$(find "$CONTENT" -type f -print -quit)" ] || fail "template content is empty: $CONTENT"

SCRATCH="$(cd "$(mktemp -d)" && pwd -P)"  # physical path: /var vs /private/var on macOS made one project two identities
trap 'rm -rf "$SCRATCH"' EXIT
W="$SCRATCH/repo"
mkdir -p "$W"

step "Copy the repository into $W"
for item in src/SharedKernel src/Host tests Directory.Build.props Directory.Packages.props \
            ModularMonolith.slnx global.json .editorconfig StyleCop.ruleset NuGet.config .config shared; do
  [ -e "$REPO/$item" ] || continue
  mkdir -p "$W/$(dirname "$item")"
  cp -R "$REPO/$item" "$W/$item"
done
find "$W" \( -name bin -o -name obj -o -name TestResults \) -type d -prune -exec rm -rf {} + 2>/dev/null || true
bash "$TEMPLATE/blank-modules.sh" "$W"  # the tracked tree has a real module now; start the scratch copy without one

step "Copy template content and substitute ModuleName=$MODULE EntityName=$ENTITY"
GEN="$SCRATCH/gen"
cp -R "$CONTENT" "$GEN"
# contents (EntityName first is irrelevant: tokens do not overlap)
while IFS= read -r -d '' f; do
  if grep -Iq . "$f"; then
    sed -i.bak \
      -e "s/EntityTableName/$ENTITY_TABLE/g" \
      -e "s/ModuleName/$MODULE/g" \
      -e "s/EntityName/$ENTITY/g" \
      -e "s/modulename/$MODULE_SCHEMA/g" "$f" && rm -f "$f.bak"
  fi
done < <(find "$GEN" -type f -print0)
# names, deepest first so parents are renamed after their children
while IFS= read -r -d '' p; do
  base="$(basename "$p")"
  new="${base//ModuleName/$MODULE}"; new="${new//EntityName/$ENTITY}"
  [ "$base" = "$new" ] || mv "$p" "$(dirname "$p")/$new"
done < <(find "$GEN" -depth -mindepth 1 -print0)
cp -R "$GEN/." "$W/"

MODDIR="$W/src/Modules/$MODULE"
[ -d "$MODDIR" ] || fail "template did not produce src/Modules/$MODULE"

step "Locate generated projects"
PROJECTS=()
while IFS= read -r p; do PROJECTS+=("$p"); done < <(find "$MODDIR" -name '*.csproj' | sort)
for layer in Domain Application Infrastructure Api Contracts; do
  [ -f "$MODDIR/ModularMonolith.Modules.$MODULE.$layer/ModularMonolith.Modules.$MODULE.$layer.csproj" ] \
    || fail "missing project ModularMonolith.Modules.$MODULE.$layer"
done
TESTS=()
while IFS= read -r p; do TESTS+=("$p"); done < <(find "$MODDIR/tests" -name '*.csproj' 2>/dev/null | sort)
[ "${#TESTS[@]}" -eq 3 ] || fail "expected 3 test projects under src/Modules/$MODULE/tests, found ${#TESTS[@]}"

SLN="$W/ModularMonolith.slnx"
step "Add projects to the scratch solution"
for p in "${PROJECTS[@]}"; do
  dotnet sln "$SLN" add "$p" --solution-folder "src/Modules/$MODULE/" --include-references false >/dev/null \
    || fail "dotnet sln add $p"
done

step "Reference the Api project from the host"
HOST="$W/src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj"
dotnet add "$HOST" reference \
  "$MODDIR/ModularMonolith.Modules.$MODULE.Api/ModularMonolith.Modules.$MODULE.Api.csproj" \
  || fail "dotnet add reference"

step "Build the scratch solution"
dotnet build "$SLN" || fail "dotnet build"

step "Create the module's initial migration"
# This script generates from the template content directly, so the wrapper's own migration step
# never ran. The module's integration tests apply its migrations to a container, so without one
# they would meet an empty schema.
INFRA="$MODDIR/ModularMonolith.Modules.$MODULE.Infrastructure"
(cd "$W" && dotnet tool restore >/dev/null) || fail "dotnet tool restore"
(cd "$W" && dotnet ef migrations add InitialCreate \
  --project "$INFRA/ModularMonolith.Modules.$MODULE.Infrastructure.csproj" \
  --startup-project "$HOST" \
  --context "${MODULE}DbContext" \
  --output-dir Persistence/Migrations >"$SCRATCH/ef.log" 2>&1) \
  || { tail -25 "$SCRATCH/ef.log" >&2; fail "dotnet ef migrations add"; }
[ -n "$(find "$INFRA/Persistence/Migrations" -name '*_InitialCreate.cs' ! -name '*.Designer.cs' -print -quit 2>/dev/null)" ] \
  || fail "no InitialCreate migration was produced"

step "Test the generated module's own test projects"
for t in "${TESTS[@]}"; do
  dotnet test --project "$t" || fail "dotnet test $(basename "$t")"
done

step "Check every example source file opens with a sample-to-delete marker"
# Example files = non-test .cs files of the module that are not skeleton (DI, module class, DbContext, factory, migrations).
EXAMPLES=()
while IFS= read -r f; do EXAMPLES+=("$f"); done < <(
  find "$MODDIR" -name '*.cs' -not -path '*/tests/*' -not -path '*/obj/*' -not -path '*/bin/*' \
    -not -path '*/Migrations/*' -not -name 'DependencyInjection.cs' -not -name "${MODULE}Module.cs" \
    -not -name "${MODULE}DbContext.cs" -not -name "${MODULE}DbContextFactory.cs" | sort)
[ "${#EXAMPLES[@]}" -gt 0 ] || fail "no example source files found: the example slice is missing"
for f in "${EXAMPLES[@]}"; do
  head -n 1 "$f" | grep -Eiq '^//.*sample.*delete' || fail "example file lacks a 'sample to delete' first-line marker: ${f#"$W"/}"
done

step "Check the README states the test-location rule"
grep -qi 'test' "$MODDIR/README.md" 2>/dev/null || fail "module README.md missing or silent on tests"

echo "verify.sh OK: module $MODULE builds and its tests pass"
