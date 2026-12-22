#!/usr/bin/env bash
# Verifies .template/module/create-module.sh (validation, collision check, generation) against a
# throwaway scratch copy of the repository. The tracked working tree is never written to.
#
# Exit 2 (invalid name) and exit 3 (collision): the message names the rule or the site, and the
# scratch tree is byte-identical afterwards. Exit 0: the module folder and its five projects exist.
# Wiring, verification, rollback (exit 4) and the solution filter are NOT asserted here (T9, T10).
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
TEMPLATE="$(cd "$HERE/.." && pwd -P)"
REPO="$(cd "$HERE/../../.." && pwd -P)"

fail() { echo "verify-wrapper.sh FAILED: $*" >&2; exit 1; }
step() { echo "==> $*"; }

SCRATCH="$(cd "$(mktemp -d)" && pwd -P)"  # physical path: /var vs /private/var on macOS
W="$SCRATCH/repo"
cleanup() {
  dotnet new uninstall "$W/.template/module" >/dev/null 2>&1 || true
  rm -rf "$SCRATCH"
}
trap cleanup EXIT

[ -f "$TEMPLATE/create-module.sh" ] || fail "$TEMPLATE/create-module.sh does not exist"
command -v dotnet >/dev/null || fail "dotnet not found"

# The reserved names are read from the repo: every const string in the Schemas class, lower-cased.
SCHEMAS_CS="$(find "$REPO/src/SharedKernel" -name Schemas.cs -print -quit)"
[ -n "$SCHEMAS_CS" ] || fail "Schemas.cs not found under src/SharedKernel"
RESERVED="$(sed -nE 's/.*const string [A-Za-z]+ = "([^"]+)".*/\1/p' "$SCHEMAS_CS")"
[ -n "$RESERVED" ] || fail "no reserved schema names found in $SCHEMAS_CS"

step "Build the scratch copy of the repository"
BASE="$SCRATCH/base"
mkdir -p "$BASE/src"
for item in src/SharedKernel src/Host tests .template Directory.Build.props Directory.Packages.props \
            ModularMonolith.slnx global.json .editorconfig StyleCop.ruleset NuGet.config .config shared; do
  [ -e "$REPO/$item" ] || continue
  mkdir -p "$BASE/$(dirname "$item")"
  cp -R "$REPO/$item" "$BASE/$item"
done
find "$BASE" \( -name bin -o -name obj -o -name TestResults \) -type d -prune -exec rm -rf {} + 2>/dev/null || true
bash "$TEMPLATE/blank-modules.sh" "$BASE"  # the tracked tree has a real module now; start without one
cp "$TEMPLATE/create-module.sh" "$BASE/.template/module/create-module.sh"

fresh() { rm -rf "$W"; cp -R "$BASE" "$W"; }
snapshot() { (cd "$W" && { find . -type d | sort; find . -type f -print0 | sort -z | xargs -0 shasum; }); }

OUT=""; CODE=0
run() { # args...  -> sets OUT and CODE, never aborts
  set +e
  OUT="$(cd "$W" && bash .template/module/create-module.sh "$@" 2>&1)"; CODE=$?
  set -e
}
contains() { grep -Eiq -- "$1" <<<"$OUT"; }

expect_refusal() { # label expected_code message_regex [args...]
  local label="$1" code="$2" rx="$3"; shift 3
  local before after; before="$(snapshot)"
  run "$@"
  after="$(snapshot)"
  [ "$CODE" = "$code" ] || fail "$label: expected exit $code, got $CODE. Output: $OUT"
  contains "$rx" || fail "$label: message does not match /$rx/. Output: $OUT"
  [ "$before" = "$after" ] || fail "$label: the tree changed although the run was refused"
  echo "    ok: $label -> exit $code"
}

step "Exit 2: invalid names, nothing written"
fresh
expect_refusal "empty name"            2 'empty'      
expect_refusal "not capitalised"       2 'capitalised' orders
expect_refusal "hyphen"                2 'capitalised' my-module
expect_refusal "space"                 2 'capitalised' "My Module"
# The defect that moved this check out of grep and into the shell: grep matches line by line, so a
# name carrying a newline passed, and every pattern later built from it then matched two
# alternatives — a wiring read-back could succeed without the wiring.
expect_refusal "newline in the name"   2 'capitalised' "$(printf 'Orders\nEvil')"
expect_refusal "regex metacharacters"  2 'capitalised' 'Orders.*'
expect_refusal "leading newline"       2 'capitalised' "$(printf '\nOrders')"
for r in $RESERVED; do
  cap="$(printf '%s' "${r:0:1}" | tr '[:lower:]' '[:upper:]')${r:1}"
  expect_refusal "reserved name $cap"  2 'reserved' "$cap"
done

step "Exit 3: collisions, each site on its own"
API="ModularMonolith.Modules.Orders.Api"
fresh; mkdir -p "$W/src/Modules/Orders/$API"; printf 'x\n' >"$W/src/Modules/Orders/$API/keep.txt"
expect_refusal "folder exists" 3 'folder' Orders
contains 'solution|host' && fail "folder collision message also names another site: $OUT"

fresh
awk -v p="    <Project Path=\"src/Modules/Orders/$API/$API.csproj\" />" \
  '{print} /<Folder Name="\/src\/">/ {print p}' "$W/ModularMonolith.slnx" >"$W/slnx.tmp" && mv "$W/slnx.tmp" "$W/ModularMonolith.slnx"
grep -q "Modules/Orders" "$W/ModularMonolith.slnx" || fail "test setup: solution entry not added"
[ ! -e "$W/src/Modules/Orders" ] || fail "test setup: folder must not exist"
expect_refusal "solution lists the project" 3 'solution' Orders
contains 'folder|host' && fail "solution collision message also names another site: $OUT"

fresh
HOSTCSPROJ="$W/src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj"
awk -v p="    <ProjectReference Include=\"..\\\\..\\\\Modules\\\\Orders\\\\$API\\\\$API.csproj\" />" \
  '{print} !d && /<ProjectReference / {print p; d=1}' "$HOSTCSPROJ" >"$W/host.tmp" && mv "$W/host.tmp" "$HOSTCSPROJ"
grep -q 'Modules.*Orders' "$HOSTCSPROJ" || fail "test setup: host dependency not added"
[ ! -e "$W/src/Modules/Orders" ] || fail "test setup: folder must not exist"
expect_refusal "host declares the dependency" 3 'host' Orders
contains 'folder|solution' && fail "host collision message also names another site: $OUT"

# The same collision with more references after it than a pipe holds. A check that pipes one grep
# into another loses the match here: the reader stops at it, and pipefail reports the cut-off writer.
awk '{print} /Modules.*Orders/ {for (i = 0; i < 2000; i++) print "    <ProjectReference Include=\"..\\..\\Padding\\Padding" i "\\Padding" i ".csproj\" />"}' \
  "$HOSTCSPROJ" >"$W/host.tmp" && mv "$W/host.tmp" "$HOSTCSPROJ"
expect_refusal "a long host file declares the dependency" 3 'host' Orders

step "Case-only differences from an existing module"
fresh; mkdir -p "$W/src/Modules/OrderItems/ModularMonolith.Modules.OrderItems.Api"
expect_refusal "Orderitems vs OrderItems (passes the grammar)" 2 'case|capitali[sz]ation' Orderitems
fresh; mkdir -p "$W/src/Modules/Orders/$API"
before="$(snapshot)"
for variant in ORDERS orders; do
  run "$variant"
  case "$CODE" in 2|3) ;; *) fail "$variant vs Orders: expected exit 2 or 3, got $CODE. Output: $OUT";; esac
  [ "$before" = "$(snapshot)" ] || fail "$variant vs Orders: the tree changed although the run was refused"
  echo "    ok: $variant vs Orders -> exit $CODE"
done

step "Exit 0: a valid, non-colliding name generates the module"
fresh
dotnet new uninstall "$REPO/.template/module" >/dev/null 2>&1 || true
run Orders
[ "$CODE" = 0 ] || fail "valid name: expected exit 0, got $CODE. Output: $OUT"
[ -d "$W/src/Modules/Orders" ] || fail "src/Modules/Orders was not created"
for layer in Domain Application Infrastructure Api Contracts; do
  p="$W/src/Modules/Orders/ModularMonolith.Modules.Orders.$layer/ModularMonolith.Modules.Orders.$layer.csproj"
  [ -f "$p" ] || fail "missing project: $p"
done

echo "verify-wrapper.sh PASSED"
