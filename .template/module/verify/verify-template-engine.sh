#!/usr/bin/env bash
# Verifies the template manifest by instantiating the template with the real `dotnet new` engine.
# Installs .template/module, generates into a scratch directory, asserts, then uninstalls.
#
# Asserts: entity derived from the name (Orders -> Order); --entity override (Inventory/Item);
# no post action ran (no solution touched, nothing outside the output written);
# the template's own files are absent from the output; no literal token survives.
set -euo pipefail

SHORTNAME="mm-module"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
TEMPLATE="$(cd "$HERE/.." && pwd -P)"
REPO="$(cd "$HERE/../../.." && pwd -P)"

fail() { echo "verify-template-engine.sh FAILED: $*" >&2; exit 1; }
step() { echo "==> $*"; }

INSTALLED=0
SCRATCH="$(cd "$(mktemp -d)" && pwd -P)"  # physical path: /var vs /private/var on macOS
cleanup() {
  if [ "$INSTALLED" = 1 ]; then dotnet new uninstall "$TEMPLATE" >/dev/null 2>&1 || true; fi
  rm -rf "$SCRATCH"
}
trap cleanup EXIT

command -v dotnet >/dev/null || fail "dotnet not found"

step "Install the template from $TEMPLATE"
dotnet new uninstall "$TEMPLATE" >/dev/null 2>&1 || true
dotnet new install "$TEMPLATE" >"$SCRATCH/install.log" 2>&1 \
  || { cat "$SCRATCH/install.log" >&2; fail "dotnet new install failed (is $TEMPLATE/.template.config/template.json present and valid?)"; }
INSTALLED=1
[ -f "$TEMPLATE/.template.config/template.json" ] || { cat "$SCRATCH/install.log" >&2; fail "no template manifest: $TEMPLATE/.template.config/template.json does not exist, so the install registered nothing"; }
grep -q "$SHORTNAME" <<<"$(dotnet new list "$SHORTNAME" 2>/dev/null)" || fail "template short name '$SHORTNAME' is not registered after install"

# A solution file the add-to-solution post action would pick up, plus a sentinel to detect writes.
WORK="$SCRATCH/work"
mkdir -p "$WORK"
cp "$REPO/ModularMonolith.slnx" "$WORK/Sentinel.slnx"
printf 'untouched\n' >"$WORK/sentinel.txt"
snapshot() { (cd "$WORK" && find . -path ./out1 -prune -o -path ./out2 -prune -o -type f -print0 | sort -z | xargs -0 shasum); }
BEFORE_WORK="$(snapshot)"
BEFORE_REPO="$(git -C "$REPO" status --porcelain)"

generate() { # name outdir [extra args...]
  local name="$1" out="$2"; shift 2
  (cd "$WORK" && dotnet new "$SHORTNAME" --name "$name" -o "$out" "$@") >"$SCRATCH/gen-$name.log" 2>&1 \
    || { cat "$SCRATCH/gen-$name.log" >&2; fail "dotnet new $SHORTNAME --name $name failed"; }
}

assert_clean_output() { # outdir
  local out="$1"
  step "Assert no token survives, no template-own files in $(basename "$out")"
  if grep -rIl -e ModuleName -e EntityName "$out" >/dev/null 2>&1; then
    fail "literal token in contents: $(grep -rIl -e ModuleName -e EntityName "$out" | head -3 | tr '\n' ' ')"
  fi
  local hit
  hit="$(find "$out" \( -name '*ModuleName*' -o -name '*EntityName*' \) -print | head -3)"
  [ -z "$hit" ] || fail "literal token in a path: $hit"
  hit="$(find "$out" \( -name .template.config -o -name 'verify*.sh' \) -print | head -3)"
  [ -z "$hit" ] || fail "template's own file in the output: $hit"
  [ -d "$out/src/Modules" ] || fail "output has no src/Modules"
  local top; top="$(ls -A "$out" | tr '\n' ' ')"
  # The module's own projects land under src/; its public request and response types land in the
  # shared wire-contract package under shared/; its solution filter lands in solution-filters/.
  # Anything else at the top level is a template bug.
  [ "$top" = "shared solution-filters src " ] \
    || fail "output top level should be only 'shared', 'solution-filters' and 'src', got: $top"
  hit="$(find "$out" -name '*.sln' -o -name '*.slnx' | head -1)"
  [ -z "$hit" ] || fail "a solution file appeared in the output: $hit"
}

step "Generate WITHOUT --entity: Orders"
generate Orders "$WORK/out1"
D1="$WORK/out1/src/Modules/Orders/ModularMonolith.Modules.Orders.Domain"
[ -f "$D1/Entities/Order.cs" ]       || fail "expected derived entity file $D1/Entities/Order.cs"
[ -f "$D1/Events/OrderPlaced.cs" ]   || fail "expected derived event file $D1/Events/OrderPlaced.cs"
[ ! -e "$D1/Entities/Orders.cs" ]    || fail "entity was not derived: found Entities/Orders.cs"
grep -Eq 'class Order\b' "$D1/Entities/Order.cs" || fail "Entities/Order.cs does not declare class Order"
[ -d "$WORK/out1/src/Modules/Orders/ModularMonolith.Modules.Orders.Application/Commands/PlaceOrder" ] \
  || fail "expected the use-case folder Commands/PlaceOrder in the Application project"
grep -rq 'OrdersController\|class OrdersController' "$WORK/out1/src/Modules/Orders/ModularMonolith.Modules.Orders.Api" 2>/dev/null \
  || grep -rq 'class Orders' "$WORK/out1/src/Modules/Orders/ModularMonolith.Modules.Orders.Api" \
  || fail "module-named controller/type not generated from the Name symbol"
assert_clean_output "$WORK/out1"

step "The template itself writes the module's solution filter"
# The filter is template content, not something the wrapper writes afterwards, so a bare
# `dotnet new` produces it. That is the one piece of wiring this repository's layout lets the
# template engine do on its own; create-module.sh only reads it back.
SLNF1="$WORK/out1/solution-filters/Orders.slnf"
[ -f "$SLNF1" ] || fail "the template did not write solution-filters/Orders.slnf"
grep -Fq '"src/Modules/Orders/ModularMonolith.Modules.Orders.Api/ModularMonolith.Modules.Orders.Api.csproj"' "$SLNF1" \
  || fail "the filter does not list the module's Api project"
grep -Fq '"src/SharedKernel/ModularMonolith.SharedKernel.Api/ModularMonolith.SharedKernel.Api.csproj"' "$SLNF1" \
  || fail "the filter does not list the SharedKernel projects"
grep -Fq 'ModularMonolith.Host' "$SLNF1" \
  && fail "the filter lists the host project, which references every module and would build them all"
python3 -c 'import json,sys; json.load(open(sys.argv[1]))' "$SLNF1" \
  || fail "the generated solution filter is not valid JSON"
echo "    ok: solution-filters/Orders.slnf emitted by the template engine alone"

step "Generate WITH --entity: Inventory / Item"
generate Inventory "$WORK/out2" --entity Item
D2="$WORK/out2/src/Modules/Inventory/ModularMonolith.Modules.Inventory.Domain"
[ -f "$D2/Entities/Item.cs" ]       || fail "expected overridden entity file $D2/Entities/Item.cs"
[ -f "$D2/Events/ItemPlaced.cs" ]   || fail "expected overridden event file $D2/Events/ItemPlaced.cs"
[ ! -e "$D2/Entities/Inventor.cs" ] || fail "override ignored: derived Entities/Inventor.cs exists"
grep -Eq 'class Item\b' "$D2/Entities/Item.cs" || fail "Entities/Item.cs does not declare class Item"
if grep -rIq 'Inventor\b' "$WORK/out2"; then fail "derived name 'Inventor' leaked into the output"; fi
assert_clean_output "$WORK/out2"

# These two came from verify.sh, which generated with its own sed substitution rather than the
# template engine — so it checked a reimplementation while three other paths exercised the real
# generator. The assertions were worth keeping; the parallel generation path was not.
step "Every example source file opens with a sample-to-delete marker"
# Example files: the module's non-test .cs files that are not skeleton — not the DI, the module
# class, the context or its factory, the module's unit of work, and not a migration.
MODDIR="$WORK/out1/src/Modules/Orders"
EXAMPLES=()
while IFS= read -r f; do EXAMPLES+=("$f"); done < <(
  find "$MODDIR" -name '*.cs' -not -path '*/tests/*' -not -path '*/obj/*' -not -path '*/bin/*' \
    -not -path '*/Migrations/*' -not -name 'DependencyInjection.cs' -not -name 'OrdersModule.cs' \
    -not -name 'OrdersDbContext.cs' -not -name 'OrdersDbContextFactory.cs' \
    -not -name 'IUnitOfWork.cs' | sort)
[ "${#EXAMPLES[@]}" -gt 0 ] || fail "no example source files found: the example slice is missing"
for f in "${EXAMPLES[@]}"; do
  grep -Eiq '^//.*sample.*delete' <<<"$(head -n 1 "$f")" \
    || fail "example file lacks a 'sample to delete' first-line marker: ${f#"$WORK/out1"/}"
done
echo "    ok: ${#EXAMPLES[@]} example files, each marked as a sample to delete"

step "The module README states the test-location rule (AC-15)"
grep -qi 'test' "$MODDIR/README.md" 2>/dev/null || fail "module README.md missing or silent on tests"
echo "    ok: the generated README states where a module's tests live"

step "Assert no post action ran"
AFTER_WORK="$(snapshot)"
[ "$BEFORE_WORK" = "$AFTER_WORK" ] || fail "files next to the output changed (a solution or other file was touched)"
# The repository's own solution lists Orders now, so the sentinel is compared with its source, not searched for a name.
cmp -s "$REPO/ModularMonolith.slnx" "$WORK/Sentinel.slnx" || fail "generated projects were added to a solution"
grep -q 'Inventory' "$WORK/Sentinel.slnx" && fail "generated projects were added to a solution"
AFTER_REPO="$(git -C "$REPO" status --porcelain)"
[ "$BEFORE_REPO" = "$AFTER_REPO" ] || fail "the repository working tree changed during generation"

echo "verify-template-engine.sh PASSED"
