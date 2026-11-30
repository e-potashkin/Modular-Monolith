#!/usr/bin/env bash
# Verifies T10 (AC-14): generating a module emits solution-filters/<Name>.slnf, against a throwaway
# scratch copy of the repository. The tracked working tree is never written to.
#
# The filter is template content — `dotnet new` writes it — and create-module.sh reads it back.
# Its SharedKernel list is therefore fixed in the template rather than read from the solution, so
# the assertion below, which compares that list against what the solution actually lists, is what
# catches a SharedKernel project added or removed since the template was last touched.
#
# Asserted project set of solution-filters/Orders.slnf (exactly this set, nothing else):
#   - the module's five layers (Domain Application Infrastructure Api Contracts)
#   - the module's three test projects (UnitTests IntegrationTests ApiTests)
#   - every project the repo's solution lists under src/SharedKernel/
#   - NOT the host project. The host references every module's Api project, so including it would
#     transitively build every module and defeat the filter; its presence is a failure.
#   Not asserted either way: the repo-level tests/ projects (architecture, host, shared-kernel tests).
#   A second module (Billing) is generated first; no project path of Billing may appear.
# Rollback (seam solution|host): no filter left, tree byte-identical, a pre-existing filter untouched.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
TEMPLATE="$(cd "$HERE/.." && pwd -P)"
REPO="$(cd "$HERE/../../.." && pwd -P)"

fail() { echo "verify-solution-filter.sh FAILED: $*" >&2; exit 1; }
step() { echo "==> $*"; }

SCRATCH="$(cd "$(mktemp -d)" && pwd -P)"
W="$SCRATCH/repo"
cleanup() {
  dotnet new uninstall "$W/.template/module" >/dev/null 2>&1 || true
  rm -rf "$SCRATCH"
}
trap cleanup EXIT

[ -f "$TEMPLATE/create-module.sh" ] || fail "$TEMPLATE/create-module.sh does not exist"
command -v dotnet >/dev/null || fail "dotnet not found"
command -v python3 >/dev/null || fail "python3 not found"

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
mkdir -p "$BASE/solution-filters"
cp "$TEMPLATE/create-module.sh" "$BASE/.template/module/create-module.sh"
DECOY_BODY='{"solution":{"path":"../ModularMonolith.slnx","projects":["src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj"]}}'
printf '%s\n' "$DECOY_BODY" >"$BASE/solution-filters/Something.slnf"

fresh() { rm -rf "$W"; cp -R "$BASE" "$W"; dotnet new uninstall "$W/.template/module" >/dev/null 2>&1 || true; }
# Tracked source only. The generator builds nothing, but this script does — it builds and tests
# the filter below — so bin/ and obj/ exist by the time a snapshot is taken. Neither is the tracked
# tree, and the next build rewrites both.
snapshot() {
  (cd "$W" && {
    find . -type d -not -path '*/bin*' -not -path '*/obj*' | sort
    find . -type f -not -path '*/bin/*' -not -path '*/obj/*' -print0 | sort -z | xargs -0 shasum
  })
}

OUT=""; CODE=0
run() { set +e; OUT="$(cd "$W" && bash .template/module/create-module.sh "$@" 2>&1)"; CODE=$?; set -e; }
decoy_ok() { [ -f "$W/solution-filters/Something.slnf" ] && [ "$(cat "$W/solution-filters/Something.slnf")" = "$DECOY_BODY" ]; }

dotnet new uninstall "$REPO/.template/module" >/dev/null 2>&1 || true

step "Success: generate an unrelated module (Billing), then Orders"
fresh
run Billing --entity Invoice
[ "$CODE" = 0 ] || fail "Billing: expected exit 0, got $CODE. Output: $OUT"
run Orders
[ "$CODE" = 0 ] || fail "Orders: expected exit 0, got $CODE. Output: $OUT"
SLNF="$W/solution-filters/Orders.slnf"
[ -f "$SLNF" ] || fail "solution-filters/Orders.slnf was not created. Output: $OUT"
[ -f "$W/solution-filters/Billing.slnf" ] || fail "solution-filters/Billing.slnf was not created"
echo "    ok: solution-filters/Orders.slnf exists"

step "Success: the filter is valid .slnf JSON naming the repo's solution"
python3 -I - "$SLNF" "$W" <<'PY' || fail "the filter is not a valid .slnf, or lists the wrong project set (see above)"
import json, os, sys
slnf, root = sys.argv[1], sys.argv[2]
try:
    d = json.load(open(slnf))
except Exception as e:
    sys.exit("not valid JSON: %s" % e)
sol = d.get("solution")
if not isinstance(sol, dict) or not isinstance(sol.get("path"), str) or not isinstance(sol.get("projects"), list):
    sys.exit('shape must be {"solution":{"path":str,"projects":[...]}}')
target = os.path.realpath(os.path.join(os.path.dirname(slnf), sol["path"].replace("\\", "/")))
if target != os.path.realpath(os.path.join(root, "ModularMonolith.slnx")):
    sys.exit("solution path %r resolves to %s, not the repo's ModularMonolith.slnx" % (sol["path"], target))
got = {p.replace("\\", "/") for p in sol["projects"]}
P = "ModularMonolith.Modules.Orders"
want = {"src/Modules/Orders/%s.%s/%s.%s.csproj" % (P, l, P, l) for l in "Domain Application Infrastructure Api Contracts".split()}
want |= {"src/Modules/Orders/tests/%s.%s/%s.%s.csproj" % (P, t, P, t) for t in "UnitTests IntegrationTests ApiTests".split()}
host = "src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj"
import re
sln = open(os.path.join(root, "ModularMonolith.slnx")).read()
sk = {m for m in re.findall(r'<Project\s+Path="([^"]+)"', sln) if m.startswith("src/SharedKernel/")}
if not sk:
    sys.exit("test bug: the solution lists no SharedKernel projects")
want |= sk
if host in got:
    sys.exit("the filter lists the host project, which references every module and would build them all")
missing = sorted(want - got)
if missing:
    sys.exit("the filter lacks: " + ", ".join(missing))
foreign = sorted(p for p in got if p.startswith("src/Modules/") and not p.startswith("src/Modules/Orders/"))
if foreign:
    sys.exit("the filter holds another module's projects: " + ", ".join(foreign))
if any("Billing" in p for p in got):
    sys.exit("the filter mentions Billing")
for p in sorted(got):
    if not os.path.isfile(os.path.join(root, p)):
        sys.exit("the filter lists a project that does not exist: " + p)
print("    ok: %d projects: 8 module, %d SharedKernel; no host; no Billing" % (len(got), len(sk)))
PY
grep -q 'Billing' "$SLNF" && fail "the Orders filter mentions Billing"
decoy_ok || fail "the pre-existing Something.slnf was changed by a successful run"

step "Success: the filter path appears in the Created: output"
printf '%s' "$OUT" | grep -Fq -- "solution-filters/Orders.slnf" || fail "the output does not list solution-filters/Orders.slnf. Output: $OUT"
echo "    ok: listed in the output"

step "Success: dotnet build and dotnet test work on the filter"
# Start from no build output. The assertion below is about what the FILTER build pulls in, so an
# earlier build of either module would make it prove nothing. Clear the slate.
find "$W/src/Modules" \( -name bin -o -name obj \) -type d -prune -exec rm -rf {} + 2>/dev/null || true
(cd "$W" && dotnet build solution-filters/Orders.slnf --nologo -v q >"$SCRATCH/build.log" 2>&1) \
  || { tail -30 "$SCRATCH/build.log" >&2; fail "dotnet build solution-filters/Orders.slnf failed"; }
[ ! -d "$W/src/Modules/Billing/ModularMonolith.Modules.Billing.Domain/bin" ] || fail "the filter build also built Billing"
(cd "$W" && dotnet test solution-filters/Orders.slnf --nologo >"$SCRATCH/test.log" 2>&1) \
  || { tail -30 "$SCRATCH/test.log" >&2; fail "dotnet test solution-filters/Orders.slnf failed"; }
grep -q 'Orders' "$SCRATCH/test.log" || fail "dotnet test on the filter did not run the Orders tests"
echo "    ok: build and test succeed; Billing was not built"

expect_rollback() { # seam
  local seam="$1" before after
  fresh
  run Billing --entity Invoice
  [ "$CODE" = 0 ] || fail "seam=$seam setup: Billing failed with $CODE. Output: $OUT"
  before="$(snapshot)"
  set +e
  OUT="$(cd "$W" && CREATE_MODULE_FORCE_FAIL="$seam" bash .template/module/create-module.sh Orders 2>&1)"; CODE=$?
  set -e
  [ "$CODE" = 4 ] || fail "seam=$seam: expected exit 4, got $CODE. Output: $OUT"
  [ ! -e "$W/solution-filters/Orders.slnf" ] || fail "seam=$seam: solution-filters/Orders.slnf was left behind"
  decoy_ok || fail "seam=$seam: the pre-existing Something.slnf was changed or removed"
  [ -f "$W/solution-filters/Billing.slnf" ] || fail "seam=$seam: Billing.slnf was removed"
  after="$(snapshot)"
  [ "$before" = "$after" ] || { diff <(printf '%s\n' "$before") <(printf '%s\n' "$after") >&2 || true
    fail "seam=$seam: the tree is not byte-identical to its pre-run snapshot"; }
  echo "    ok: seam=$seam -> exit 4, no filter left, byte-identical, other filters intact"
}

step "Rollback: no filter is left behind"
expect_rollback solution
expect_rollback host

echo "verify-solution-filter.sh PASSED"
