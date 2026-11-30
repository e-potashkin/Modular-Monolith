#!/usr/bin/env bash
# Verifies AC-17: a module the generator emits is exactly the template with its symbols substituted,
# so a correction made to the generated output was made in the generator too.
#
# Generates a throwaway module with create-module.sh into a scratch copy of the repository, then
# substitutes the template's symbols for the same names and diffs the two. The tracked modules are
# never the target: a module is free to change after it is generated. Writes nothing outside its
# scratch directory.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
TEMPLATE="$(cd "$HERE/.." && pwd -P)"
REPO="$(cd "$HERE/../../.." && pwd -P)"

# A name no tracked module or reserved schema uses; create-module.sh refuses a collision (exit 3).
MODULE="${1:-ParityProbe}"
ENTITY="${2:-ProbeItem}"
SCHEMA="$(printf '%s' "$MODULE" | tr '[:upper:]' '[:lower:]')"
TABLE="$(printf '%s' "$ENTITY" | tr '[:upper:]' '[:lower:]')"
case "$TABLE" in *s) ;; *) TABLE="${TABLE}s" ;; esac

fail() { echo "verify-parity.sh FAILED: $*" >&2; exit 1; }
step() { echo "==> $*"; }

command -v dotnet >/dev/null || fail "dotnet not found"
[ ! -e "$REPO/src/Modules/$MODULE" ] || fail "src/Modules/$MODULE is tracked; pick another throwaway name"

SCRATCH="$(cd "$(mktemp -d)" && pwd -P)"  # physical path: /var vs /private/var on macOS
W="$SCRATCH/repo"
EXPECTED="$SCRATCH/expected"
cleanup() {
  dotnet new uninstall "$W/.template/module" >/dev/null 2>&1 || true
  rm -rf "$SCRATCH"
}
trap cleanup EXIT

step "Build the scratch copy of the repository"
mkdir -p "$W/src"
for item in src/SharedKernel src/Host tests .template Directory.Build.props Directory.Packages.props \
            ModularMonolith.slnx global.json .editorconfig StyleCop.ruleset NuGet.config .config shared; do
  [ -e "$REPO/$item" ] || continue
  mkdir -p "$W/$(dirname "$item")"
  cp -R "$REPO/$item" "$W/$item"
done
find "$W" \( -name bin -o -name obj -o -name TestResults \) -type d -prune -exec rm -rf {} + 2>/dev/null || true
bash "$TEMPLATE/blank-modules.sh" "$W"  # start without a module, as ci-generate-and-build.sh does

step "Generate $MODULE / $ENTITY into the scratch copy"
dotnet new uninstall "$REPO/.template/module" >/dev/null 2>&1 || true
OUT="$(cd "$W" && bash .template/module/create-module.sh "$MODULE" --entity "$ENTITY" 2>&1)" \
  || fail "create-module.sh did not exit 0. Output: $OUT"
[ -d "$W/src/Modules/$MODULE" ] || fail "src/Modules/$MODULE was not generated"

step "Substitute the template's symbols for $MODULE / $ENTITY"
mkdir -p "$EXPECTED"
cp -R "$TEMPLATE/content/." "$EXPECTED/"
while IFS= read -r -d '' f; do
  if grep -Iq . "$f"; then
    sed -i.bak \
      -e "s/EntityTableName/$TABLE/g" \
      -e "s/ModuleName/$MODULE/g" \
      -e "s/EntityName/$ENTITY/g" \
      -e "s/modulename/$SCHEMA/g" "$f" && rm -f "$f.bak"
  fi
done < <(find "$EXPECTED" -type f -print0)
while IFS= read -r -d '' p; do
  base="$(basename "$p")"
  new="${base//ModuleName/$MODULE}"; new="${new//EntityName/$ENTITY}"
  [ "$base" = "$new" ] || mv "$p" "$(dirname "$p")/$new"
done < <(find "$EXPECTED" -depth -mindepth 1 -print0)

# Migrations are excluded: the generator creates none, and the template carries none. A module's
# migrations are written by its author against the schema they designed, so they are the module's
# own and were never the template's to match.
step "Diff the substituted template against the generated src/Modules/$MODULE"
diff -r --exclude=bin --exclude=obj --exclude=Migrations \
  "$EXPECTED/src/Modules/$MODULE" "$W/src/Modules/$MODULE" \
  || fail "generated src/Modules/$MODULE differs from the template. Fix the generator, not only the module (AC-17)."
echo "    ok: identical to the template's output"

step "Diff the module's folder in the shared wire contract"
diff -r --exclude=bin --exclude=obj \
  "$EXPECTED/shared/ModularMonolith.Contracts/$MODULE" "$W/shared/ModularMonolith.Contracts/$MODULE" \
  || fail "generated shared/ModularMonolith.Contracts/$MODULE differs from the template (AC-17)."
echo "    ok: identical to the template's output"

echo "verify-parity.sh PASSED"
