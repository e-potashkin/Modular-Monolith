#!/usr/bin/env bash
# Verifies the wiring, verification and rollback of .template/module/create-module.sh (T9) against a
# throwaway scratch copy of the repository. The tracked working tree is never written to.
#
# Exit 0: the solution lists the module's eight projects (five plus three test projects), the host
#   references the module's Api project, the success output lists every created file, both changed
#   files and the elapsed time, and the scratch solution builds.
# Exit 4: simulated through the test seam CREATE_MODULE_FORCE_FAIL=solution|host. With the seam set,
#   the wrapper must SKIP the real wiring command for that target but still run its REAL read-back
#   verification and REAL rollback. The scratch tree must be byte-identical to its pre-run snapshot,
#   and unrelated files inside src/Modules must survive (the rollback never deletes by pattern).
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
TEMPLATE="$(cd "$HERE/.." && pwd -P)"
REPO="$(cd "$HERE/../../.." && pwd -P)"

fail() { echo "verify-wrapper-rollback.sh FAILED: $*" >&2; exit 1; }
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
# Tracked source only. Creating the module's initial migration builds the host, and MSBuild writes
# bin/ and obj/ for every project in the dependency graph — restoring all of that is neither
# possible nor what "the checkout is as it was" means. Build output is derived: the next build
# rewrites it. The ONE piece that is not safely derived is the host's own obj/, whose
# project.assets.json is regenerated from a csproj that references the new module; the rollback
# restores that, and the assertion below covers it explicitly.
snapshot() {
  (cd "$W" && {
    find . -type d -not -path '*/bin*' -not -path '*/obj*' | sort
    find . -type f -not -path '*/bin/*' -not -path '*/obj/*' -print0 | sort -z | xargs -0 shasum
  })
}

# The host's package assets must not survive a rollback naming projects it has deleted.
host_assets_mention_module() {
  local assets="$W/src/Host/ModularMonolith.Host/obj/project.assets.json"
  [ -f "$assets" ] || return 1
  grep -q "ModularMonolith.Modules.$1" "$assets"
}
# Source files only. Generating a module creates its initial migration, which builds the host, so
# bin and obj appear; they are build output, not files the generator handed the author, and the
# success report does not list them.
filelist() { (cd "$W" && find . -type f -not -path '*/bin/*' -not -path '*/obj/*' | sed 's|^\./||' | sort); }

OUT=""; CODE=0
run() { # args...  -> sets OUT and CODE, never aborts; honours env assignments made by the caller
  set +e
  OUT="$(cd "$W" && bash .template/module/create-module.sh "$@" 2>&1)"; CODE=$?
  set -e
}
contains() { printf '%s' "$OUT" | grep -Eiq -- "$1"; }

SLNX_REL="ModularMonolith.slnx"
HOST_REL="src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj"
PREFIX="ModularMonolith.Modules.Orders"
LAYERS="Domain Application Infrastructure Api Contracts"
TESTS="UnitTests IntegrationTests ApiTests"

dotnet new uninstall "$REPO/.template/module" >/dev/null 2>&1 || true

step "Exit 0: the wiring takes"
fresh
before_files="$(filelist)"
before_sln="$(shasum "$W/$SLNX_REL")"; before_host="$(shasum "$W/$HOST_REL")"
run Orders
[ "$CODE" = 0 ] || fail "valid name: expected exit 0, got $CODE. Output: $OUT"
after_files="$(filelist)"

for l in $LAYERS; do
  grep -Eq "<Project[[:space:]]+Path=\"src/Modules/Orders/$PREFIX.$l/$PREFIX.$l.csproj\"" "$W/$SLNX_REL" \
    || fail "the solution does not list the $l project"
done
for t in $TESTS; do
  grep -Eq "<Project[[:space:]]+Path=\"src/Modules/Orders/tests/$PREFIX.$t/$PREFIX.$t.csproj\"" "$W/$SLNX_REL" \
    || fail "the solution does not list the $t test project"
done
grep -E '<ProjectReference' "$W/$HOST_REL" | grep -Eq "Modules[\\/]Orders[\\/]$PREFIX.Api[\\/]$PREFIX.Api.csproj" \
  || fail "the host project has no ProjectReference to the module's Api project"
[ "$before_sln" != "$(shasum "$W/$SLNX_REL")" ] || fail "the solution file is unchanged after a successful run"
[ "$before_host" != "$(shasum "$W/$HOST_REL")" ] || fail "the host project file is unchanged after a successful run"
echo "    ok: solution lists 8 projects, host references the Api project"

step "Exit 0: the output lists every created file, both changed files and the elapsed time"
created="$(comm -13 <(printf '%s\n' "$before_files") <(printf '%s\n' "$after_files"))"
[ -n "$created" ] || fail "no file was created"
while IFS= read -r f; do
  printf '%s' "$OUT" | grep -Fq -- "$f" || fail "the output does not list the created file $f"
done <<<"$created"
printf '%s' "$OUT" | grep -Fq -- "$SLNX_REL" || fail "the output does not list the changed file $SLNX_REL"
# The package restores are reported apart from the elapsed time, because the §6 target is
# "<= 30 s excluding package restore" and is measured by the elapsed figure. Only the restores are
# excluded: the build the migration needs is the generator's own work and stays inside it.
printf '%s' "$OUT" | grep -Eq '^Elapsed: [0-9]+s \(plus [0-9]+s restoring packages\)$' \
  || fail "the elapsed line does not report the package-restore time separately. Output: $OUT"
printf '%s' "$OUT" | grep -Fq 'Next step: apply the migrations' \
  || fail "the output does not tell the author how to apply the migrations"
printf '%s' "$OUT" | grep -Fq -- "$HOST_REL" || fail "the output does not list the changed file $HOST_REL"
contains '[0-9]+(\.[0-9]+)?[[:space:]]*(ms|s|sec|seconds)([^a-z]|$)' || fail "the output does not state the elapsed time. Output: $OUT"
echo "    ok: $(printf '%s\n' "$created" | wc -l | tr -d ' ') created files, 2 changed files, elapsed time"

step "Exit 0: the scratch solution still builds"
(cd "$W" && dotnet build ModularMonolith.slnx --nologo -v q >"$SCRATCH/build.log" 2>&1) \
  || { tail -30 "$SCRATCH/build.log" >&2; fail "dotnet build of the wired solution failed"; }
echo "    ok: dotnet build succeeded"

expect_rollback() { # seam_value changed_site_regex
  local seam="$1" site_rx="$2" before after
  fresh
  dotnet new uninstall "$W/.template/module" >/dev/null 2>&1 || true
  # Decoys that a pattern-based rollback (rm src/Modules/*, rm -rf src/Modules) would destroy.
  : >"$W/src/Modules/.gitkeep"
  printf 'keep me\n' >"$W/src/Modules/NotesForMe.txt"
  # The base copy is pruned of every bin and obj, so without this the host's build output never
  # pre-exists and only the rollback's REMOVE path runs — its restore path would have no test.
  mkdir -p "$W/src/Host/ModularMonolith.Host/obj" "$W/src/Host/ModularMonolith.Host/bin"
  printf 'pre-existing\n' >"$W/src/Host/ModularMonolith.Host/obj/marker.txt"
  printf 'pre-existing\n' >"$W/src/Host/ModularMonolith.Host/bin/marker.txt"
  before="$(snapshot)"
  set +e
  OUT="$(cd "$W" && CREATE_MODULE_FORCE_FAIL="$seam" bash .template/module/create-module.sh Orders 2>&1)"; CODE=$?
  set -e
  [ "$CODE" = 4 ] || fail "seam=$seam: expected exit 4, got $CODE. Output: $OUT"
  contains "$site_rx" || fail "seam=$seam: the output does not name the change that did not take (/$site_rx/). Output: $OUT"
  contains 'restored' || fail "seam=$seam: the output does not state the checkout was restored. Output: $OUT"
  contains '^(Created|Changed|Next step):' \
    && fail "seam=$seam: the output resembles success. Output: $OUT"
  after="$(snapshot)"
  [ ! -e "$W/src/Modules/Orders" ] || fail "seam=$seam: the module folder was not removed"
  [ -f "$W/src/Modules/.gitkeep" ] || fail "seam=$seam: the rollback deleted src/Modules/.gitkeep (deleted by pattern)"
  [ -f "$W/src/Modules/NotesForMe.txt" ] || fail "seam=$seam: the rollback deleted src/Modules/NotesForMe.txt (deleted by pattern)"
  [ "$before" = "$after" ] || { diff <(printf '%s\n' "$before") <(printf '%s\n' "$after") >&2 || true
    fail "seam=$seam: the tracked tree is not byte-identical to its pre-run snapshot"; }
  ! host_assets_mention_module Orders \
    || fail "seam=$seam: the host's project.assets.json still names the rolled-back module, so a later --no-restore build resolves against projects that are gone"
  # Both, and on every seam: three of the four fail before anything is built, so build output the
  # run never wrote must still be exactly as the author left it. Neither is tracked, so a rollback
  # that destroys it cannot be undone with git.
  for out in obj bin; do
    [ "$(cat "$W/src/Host/ModularMonolith.Host/$out/marker.txt" 2>/dev/null)" = "pre-existing" ] \
      || fail "seam=$seam: the host's $out was not restored to what it was before the run"
  done
  [ ! -e "$W/src/Host/ModularMonolith.Host/obj/host-obj" ] \
    || fail "seam=$seam: the backup was copied INSIDE the surviving directory instead of replacing it"
  echo "    ok: seam=$seam -> exit 4, named, restored, byte-identical, decoys intact"
}

step "Exit 4: a solution change that does not take is rolled back"
expect_rollback solution 'solution|slnx'
step "Exit 4: a host change that does not take is rolled back, undoing the solution change that did take"
expect_rollback host 'host'
step "Exit 4: a solution filter that cannot be written is rolled back, leaving no empty directory"
expect_rollback filter 'filter|slnf'
step "Exit 4: an initial migration that cannot be created is rolled back"
expect_rollback migration 'migration'

step "Exit 5: a rollback that cannot finish says so, and names what is still there"
# Exit 5 exists so a caller reading only the status can tell a restored checkout from one that
# needs a hand. The solution file is made unwritable, so the rollback's restore of it fails.
#
# The seam is the read-only file itself, not CREATE_MODULE_FORCE_FAIL: the unwritable solution
# makes the wiring step fail first, and the rollback that follows is the one under test.
if [ "$(id -u)" = 0 ]; then
  echo "    skipped: running as root, where chmod a-w does not stop a write"
else
fresh
dotnet new uninstall "$W/.template/module" >/dev/null 2>&1 || true
chmod a-w "$W/ModularMonolith.slnx"
# The premise: the file really is unwritable for this user. Without it the case would silently
# prove nothing, because the rollback would simply succeed.
if (: >>"$W/ModularMonolith.slnx") 2>/dev/null; then
  # Git Bash on Windows largely ignores chmod, and so does a filesystem mounted without
  # permissions. The case cannot hold there, which is not the generator's fault: say so and move
  # on rather than failing a run for something it cannot control.
  chmod u+w "$W/ModularMonolith.slnx"
  echo "    skipped: this filesystem does not honour chmod, so the restore cannot be made to fail"
  SKIP_EXIT_5=yes
fi
if [ "${SKIP_EXIT_5:-no}" = yes ]; then
  :
else
set +e
OUT="$(cd "$W" && bash .template/module/create-module.sh Orders 2>&1)"; CODE=$?
set -e
chmod u+w "$W/ModularMonolith.slnx"
[ "$CODE" = 5 ] || fail "a rollback that could not restore the solution exited $CODE, expected 5. Output: $OUT"
contains 'could not undo' || fail "exit 5 does not say the rollback could not undo its work. Output: $OUT"
contains 'ModularMonolith.slnx' || fail "exit 5 does not name the path that is still there. Output: $OUT"
contains 'by hand' || fail "exit 5 does not tell the author the clean-up is theirs. Output: $OUT"
echo "    ok: exit 5 -> named the path, told the author it is theirs"
fi
fi

echo "verify-wrapper-rollback.sh PASSED"
