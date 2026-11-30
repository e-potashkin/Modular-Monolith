#!/usr/bin/env bash
# Verifies AC-17: the repository's first real module is the generator's output, not hand-written,
# and any correction made to the output was made in the generator too.
#
# Substitutes the template's symbols for the module's own names and diffs the result against the
# tracked module. Reads only; writes nothing outside its scratch directory.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
TEMPLATE="$(cd "$HERE/.." && pwd -P)"
REPO="$(cd "$HERE/../../.." && pwd -P)"

MODULE="${1:-Orders}"
ENTITY="${2:-${MODULE%s}}"
SCHEMA="$(printf '%s' "$MODULE" | tr '[:upper:]' '[:lower:]')"
TABLE="$(printf '%s' "$ENTITY" | tr '[:upper:]' '[:lower:]')"
case "$TABLE" in *s) ;; *) TABLE="${TABLE}s" ;; esac

fail() { echo "verify-parity.sh FAILED: $*" >&2; exit 1; }
step() { echo "==> $*"; }

[ -d "$REPO/src/Modules/$MODULE" ] || fail "src/Modules/$MODULE does not exist"

SCRATCH="$(cd "$(mktemp -d)" && pwd -P)"
trap 'rm -rf "$SCRATCH"' EXIT

step "Substitute the template's symbols for $MODULE / $ENTITY"
cp -R "$TEMPLATE/content/." "$SCRATCH/"
while IFS= read -r -d '' f; do
  if grep -Iq . "$f"; then
    sed -i.bak \
      -e "s/EntityTableName/$TABLE/g" \
      -e "s/ModuleName/$MODULE/g" \
      -e "s/EntityName/$ENTITY/g" \
      -e "s/modulename/$SCHEMA/g" "$f" && rm -f "$f.bak"
  fi
done < <(find "$SCRATCH" -type f -print0)
while IFS= read -r -d '' p; do
  base="$(basename "$p")"
  new="${base//ModuleName/$MODULE}"; new="${new//EntityName/$ENTITY}"
  [ "$base" = "$new" ] || mv "$p" "$(dirname "$p")/$new"
done < <(find "$SCRATCH" -depth -mindepth 1 -print0)

# Migrations are excluded: the generator creates none, and the template carries none. A module's
# migrations are written by its author against the schema they designed, so they are the module's
# own and were never the template's to match.
step "Diff the substituted template against src/Modules/$MODULE"
diff -r --exclude=bin --exclude=obj --exclude=Migrations \
  "$SCRATCH/src/Modules/$MODULE" "$REPO/src/Modules/$MODULE" \
  || fail "src/Modules/$MODULE differs from the template. Fix the generator, not only the module (AC-17)."
echo "    ok: identical to the template's output"

step "Diff the module's folder in the shared wire contract"
diff -r --exclude=bin --exclude=obj \
  "$SCRATCH/shared/ModularMonolith.Contracts/$MODULE" "$REPO/shared/ModularMonolith.Contracts/$MODULE" \
  || fail "shared/ModularMonolith.Contracts/$MODULE differs from the template (AC-17)."
echo "    ok: identical to the template's output"

echo "verify-parity.sh PASSED"
