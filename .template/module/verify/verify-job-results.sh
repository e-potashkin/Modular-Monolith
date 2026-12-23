#!/usr/bin/env bash
# Checks .github/scripts/check-job-results.sh, which decides whether the ci-ok gate passes.
#
# The gate forgives one thing: a macOS job no hosted runner ever picked up. The cases that matter
# most are the ones it must NOT forgive, because each looks similar from the job's result alone.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
REPO="$(cd "$HERE/../../.." && pwd -P)"
SCRIPT="$REPO/.github/scripts/check-job-results.sh"

fail() { echo "verify-job-results.sh FAILED: $*" >&2; exit 1; }
step() { echo "==> $*"; }

[ -f "$SCRIPT" ] || fail "$SCRIPT does not exist"

SCRATCH="$(mktemp -d "${TMPDIR:-/tmp}/verify-job-results.XXXXXX")"
trap 'rm -rf "$SCRATCH"' EXIT

# needs <build-and-test result> <generator-cross-os result>: the shape of toJSON(needs)
needs() {
  printf '{"changes":{"result":"success","outputs":{"code":"true"}},"parity":{"result":"success","outputs":{}},'
  printf '"build-and-test":{"result":"%s","outputs":{}},"generator-cross-os":{"result":"%s","outputs":{}}}' "$1" "$2"
}

# job <name> <conclusion> <runner id> <steps>: one entry of the run's job list, as the API returns it
job() { printf '{"name":"%s","status":"completed","conclusion":"%s","runner_id":%s,"steps":%s}' "$1" "$2" "$3" "$4"; }
jobs() { local IFS=,; printf '{"total_count":%d,"jobs":[%s]}' "$#" "$*"; }

RAN='[{"name":"Set up job","conclusion":"success"}]'
WIN_OK="$(job 'generator-cross-os (windows-latest)' success 1000000717 "$RAN")"
WIN_FAILED="$(job 'generator-cross-os (windows-latest)' failure 1000000717 "$RAN")"
WIN_NEVER="$(job 'generator-cross-os (windows-latest)' cancelled 0 '[]')"
# The two shapes GitHub has returned here for a job no runner picked up: 0 and null.
MAC_NEVER="$(job 'generator-cross-os (macos-latest)' cancelled 0 '[]')"
MAC_NEVER_NULL="$(job 'generator-cross-os (macos-latest)' cancelled null '[]')"
MAC_STOPPED="$(job 'generator-cross-os (macos-latest)' cancelled 1000000718 "$RAN")"
MAC_FAILED="$(job 'generator-cross-os (macos-latest)' failure 1000000718 "$RAN")"

# expect <pass|fail> <what> <needs json> <jobs json>
expect() {
  local want="$1" what="$2" got=pass
  printf '%s' "$4" >"$SCRATCH/jobs.json"
  OUT="$(NEEDS="$3" JOBS_FILE="$SCRATCH/jobs.json" bash "$SCRIPT" 2>&1)" || got=fail
  [ "$got" = "$want" ] || fail "$what: expected $want, got $got. Output: $OUT"
  echo "    ok: $want <- $what"
}

step "Every job that passed or was not needed passes the gate"
expect pass "all succeeded" "$(needs success success)" "$(jobs)"
expect pass "some were skipped" "$(needs skipped skipped)" "$(jobs)"

step "The happy path never reads the job list, so the gate does not depend on the API"
NEEDS="$(needs success success)" JOBS_FILE="$SCRATCH/absent.json" bash "$SCRIPT" >/dev/null \
  || fail "the gate read the job list although every job succeeded"

step "A macOS job no runner picked up passes, with a warning"
expect pass "macOS never started" "$(needs success cancelled)" "$(jobs "$WIN_OK" "$MAC_NEVER")"
grep -q '^::warning' <<<"$OUT" || fail "the gate forgave the macOS job without a warning. Output: $OUT"
expect pass "macOS never started, null runner" "$(needs success cancelled)" "$(jobs "$WIN_OK" "$MAC_NEVER_NULL")"

step "A macOS job that started is never forgiven"
expect fail "macOS failed" "$(needs success failure)" "$(jobs "$WIN_OK" "$MAC_FAILED")"
expect fail "macOS was stopped or timed out" "$(needs success cancelled)" "$(jobs "$WIN_OK" "$MAC_STOPPED")"

step "The Windows job is never forgiven, whatever happened to macOS"
expect fail "Windows failed, macOS never started" "$(needs success failure)" "$(jobs "$WIN_FAILED" "$MAC_NEVER")"
expect fail "the same, reported as cancelled" "$(needs success cancelled)" "$(jobs "$WIN_FAILED" "$MAC_NEVER")"
expect fail "neither started" "$(needs success cancelled)" "$(jobs "$WIN_NEVER" "$MAC_NEVER")"
expect fail "Windows is missing from the list" "$(needs success cancelled)" "$(jobs "$MAC_NEVER")"

step "Another job's failure fails the gate, even beside a macOS job that never started"
expect fail "build-and-test failed" "$(needs failure success)" "$(jobs)"
expect fail "build-and-test cancelled" "$(needs cancelled success)" "$(jobs)"
expect fail "build-and-test failed, macOS never started" "$(needs failure cancelled)" "$(jobs "$WIN_OK" "$MAC_NEVER")"

step "What cannot be read fails the gate"
expect fail "an empty job list" "$(needs success cancelled)" "$(jobs)"
expect fail "a job list that is not JSON" "$(needs success cancelled)" "not json"
expect fail "needs that is not JSON" "not json" "$(jobs)"
expect fail "needs that names no job" "{}" "$(jobs)"

echo "verify-job-results.sh PASSED"
